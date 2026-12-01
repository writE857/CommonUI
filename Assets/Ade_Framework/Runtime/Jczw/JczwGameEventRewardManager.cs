using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ade_Framework.Jczw
{
    public sealed class JczwAchievementManager : SingleMono<JczwAchievementManager>
    {
        private JczwClientConfig clientConfig;
        private IAchievementTaskReporter reporter;
        private IJczwPendingAchievementClaimStore pendingClaimStore;
        private CancellationTokenSource claimCancellation;
        private JczwAchievementClaimState state = JczwAchievementClaimState.Idle;
        private bool isClaiming;

        public event Action<JczwAchievementClaimState> StateChanged;

        /// <summary>
        /// Optional durable receipt handoff. Return false to retain the original
        /// pending request and its idempotency key for a later retry.
        /// </summary>
        public Func<JczwPendingAchievementClaim, JczwAchievementClaimResult, bool> BeforeAcknowledgingReward { get; set; }

        public JczwAchievementClaimState State { get { return state; } }
        public bool IsClaiming { get { return isClaiming; } }

        private void Awake()
        {
            EnsureDependencies();
        }

        public override void OnDestroy()
        {
            if (claimCancellation != null)
            {
                claimCancellation.Cancel();
                claimCancellation.Dispose();
                claimCancellation = null;
            }

            base.OnDestroy();
        }

        public void Configure(
            JczwClientConfig config,
            IAchievementTaskReporter taskReporter,
            IJczwPendingAchievementClaimStore store = null)
        {
            if (isClaiming)
            {
                throw new InvalidOperationException("Cannot reconfigure achievement claiming while a claim is in progress.");
            }

            if (config != null)
            {
                clientConfig = config;
            }

            reporter = taskReporter ?? new DisabledAchievementTaskReporter();
            if (store != null)
            {
                pendingClaimStore = store;
            }

            EnsureDependencies();
        }

        public void ClaimTask(
            int taskId,
            JczwSession session,
            Action<JczwAchievementClaimResult> onRewarded,
            Action<JczwAchievementClaimError> onFailure)
        {
            EnsureDependencies();
            if (isClaiming)
            {
                JczwLog.Warning("Achievement", "CLAIM_REJECT reason=IN_PROGRESS taskId=" + taskId);
                onFailure?.Invoke(JczwAchievementClaimError.Create(
                    JczwAchievementClaimState.BlockingError,
                    "Another achievement task claim is already in progress."));
                return;
            }

            if (taskId <= 0)
            {
                SetState(JczwAchievementClaimState.BlockingError);
                JczwLog.Warning("Achievement", "CLAIM_REJECT reason=INVALID_TASK_ID");
                onFailure?.Invoke(JczwAchievementClaimError.Create(state, "TaskID is required."));
                return;
            }

            if (session == null || !session.IsUsableFor(clientConfig))
            {
                SetState(JczwAchievementClaimState.BlockingError);
                JczwLog.Warning("Achievement", "CLAIM_REJECT reason=SESSION_UNAVAILABLE taskId=" + taskId);
                onFailure?.Invoke(JczwAchievementClaimError.Create(
                    state,
                    "A valid JCZW session is required before claiming an achievement task."));
                return;
            }

            JczwPendingAchievementClaim pendingClaim;
            bool reused = pendingClaimStore.TryLoad(clientConfig.platform, out pendingClaim);
            if (reused && !pendingClaim.BelongsTo(session))
            {
                SetState(JczwAchievementClaimState.BlockingError);
                JczwLog.Warning("Achievement", "PENDING_IDENTITY_MISMATCH action=KEEP");
                onFailure?.Invoke(JczwAchievementClaimError.Create(state,
                    "A pending reward belongs to another account. Return to that account and retry before starting another claim."));
                return;
            }

            if (reused && pendingClaim.task_id != taskId)
            {
                SetState(JczwAchievementClaimState.BlockingError);
                JczwLog.Warning("Achievement", string.Format(
                    "CLAIM_REJECT reason=PENDING_TASK_MISMATCH requestTaskId={0} pendingTaskId={1}",
                    taskId,
                    pendingClaim.task_id));
                onFailure?.Invoke(JczwAchievementClaimError.Create(
                    state,
                    "Resolve or discard the pending achievement task before claiming another task."));
                return;
            }

            if (!reused)
            {
                pendingClaim = new JczwPendingAchievementClaim
                {
                    task_id = taskId,
                    client_event_id = Guid.NewGuid().ToString("N"),
                    project_id = clientConfig.projectId,
                    user_id = session.user_id,
                    platform = session.platform,
                    created_at_unix_seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                pendingClaimStore.Save(clientConfig.platform, pendingClaim);
            }

            JczwLog.Info("Achievement", string.Format(
                "CLAIM_START taskId={0} pendingReused={1}",
                taskId,
                reused));
            isClaiming = true;
            SetState(JczwAchievementClaimState.Claiming);
            claimCancellation = new CancellationTokenSource();
            _ = ExecuteClaimAsync(pendingClaim, onRewarded, onFailure, claimCancellation.Token);
        }

        public bool TryGetPendingTask(JczwSession session, out int taskId)
        {
            EnsureDependencies();
            taskId = 0;
            JczwPendingAchievementClaim pendingClaim;
            if (!pendingClaimStore.TryLoad(clientConfig.platform, out pendingClaim)
                || pendingClaim == null
                || !pendingClaim.BelongsTo(session))
            {
                return false;
            }

            taskId = pendingClaim.task_id;
            return true;
        }

        public void DiscardPendingTask()
        {
            EnsureDependencies();
            if (isClaiming)
            {
                throw new InvalidOperationException("Cannot discard a pending achievement task while claiming it.");
            }

            pendingClaimStore.Clear(clientConfig.platform);
            SetState(JczwAchievementClaimState.Idle);
        }

        private async Task ExecuteClaimAsync(
            JczwPendingAchievementClaim pendingClaim,
            Action<JczwAchievementClaimResult> onRewarded,
            Action<JczwAchievementClaimError> onFailure,
            CancellationToken cancellationToken)
        {
            JczwAchievementClaimResult result;
            try
            {
                Task<JczwAchievementClaimResult> claimTask = reporter.ClaimAsync(
                    pendingClaim.task_id,
                    pendingClaim.client_event_id,
                    cancellationToken);
                if (claimTask == null)
                {
                    throw new JczwAchievementClaimException(
                        JczwAchievementFailureKind.Blocking,
                        "Achievement reporter returned no task.");
                }

                result = await claimTask;
            }
            catch (JczwAchievementClaimException exception)
            {
                DisposeClaimCancellation();
                CompleteFailure(exception.FailureKind, exception.Message, onFailure);
                return;
            }
            catch (OperationCanceledException)
            {
                DisposeClaimCancellation();
                CompleteFailure(
                    JczwAchievementFailureKind.Retryable,
                    "Achievement task claim was canceled before completion.",
                    onFailure);
                return;
            }
            catch (Exception)
            {
                DisposeClaimCancellation();
                CompleteFailure(
                    JczwAchievementFailureKind.Retryable,
                    "Achievement task reporter failed unexpectedly.",
                    onFailure);
                return;
            }

            DisposeClaimCancellation();
            if (result == null || !result.IsValid(pendingClaim.client_event_id, pendingClaim.task_id))
            {
                CompleteFailure(
                    JczwAchievementFailureKind.Blocking,
                    "Achievement task response is incomplete.",
                    onFailure);
                return;
            }

            try
            {
                if (BeforeAcknowledgingReward != null && !BeforeAcknowledgingReward(pendingClaim, result))
                {
                    CompleteFailure(JczwAchievementFailureKind.Retryable,
                        "Server reward received, but its local receipt could not be saved. Retry the same task.", onFailure);
                    return;
                }
            }
            catch (Exception)
            {
                CompleteFailure(JczwAchievementFailureKind.Retryable,
                    "Local reward receipt storage failed. The original request was retained for retry.", onFailure);
                return;
            }

            isClaiming = false;
            try
            {
                pendingClaimStore.Clear(clientConfig.platform);
            }
            catch (Exception)
            {
                CompleteFailure(JczwAchievementFailureKind.Retryable,
                    "Reward receipt was saved, but pending request cleanup failed. Retry the same task.", onFailure);
                return;
            }
            SetState(JczwAchievementClaimState.Rewarded);
            JczwLog.Info("Achievement", string.Format(
                "CLAIM_SUCCESS taskId={0} creditsAwarded={1} couponBalanceAfter={2} gameRewardCount={3}",
                pendingClaim.task_id,
                result.credits_awarded,
                result.coupon_balance_after,
                result.Event.RewardID.Length));
            try
            {
                onRewarded?.Invoke(result);
            }
            catch (Exception)
            {
                JczwLog.Warning("Achievement", "REWARDED_CALLBACK_FAILED");
            }
        }

        private void CompleteFailure(
            JczwAchievementFailureKind failureKind,
            string message,
            Action<JczwAchievementClaimError> onFailure)
        {
            isClaiming = false;
            JczwAchievementClaimState nextState;
            bool requiresRelogin = false;
            switch (failureKind)
            {
                case JczwAchievementFailureKind.TaskUnavailable:
                    nextState = JczwAchievementClaimState.TaskUnavailable;
                    pendingClaimStore.Clear(clientConfig.platform);
                    break;
                case JczwAchievementFailureKind.Blocking:
                    nextState = JczwAchievementClaimState.BlockingError;
                    pendingClaimStore.Clear(clientConfig.platform);
                    break;
                case JczwAchievementFailureKind.Unauthorized:
                    nextState = JczwAchievementClaimState.RetryableError;
                    requiresRelogin = true;
                    break;
                default:
                    nextState = JczwAchievementClaimState.RetryableError;
                    break;
            }

            SetState(nextState);
            JczwLog.Warning("Achievement", string.Format(
                "CLAIM_FAILED failureKind={0} state={1} retryable={2} requiresRelogin={3}",
                failureKind,
                nextState,
                nextState == JczwAchievementClaimState.RetryableError,
                requiresRelogin));
            onFailure?.Invoke(JczwAchievementClaimError.Create(nextState, message, requiresRelogin));
        }

        private void DisposeClaimCancellation()
        {
            if (claimCancellation == null)
            {
                return;
            }

            claimCancellation.Dispose();
            claimCancellation = null;
        }

        private void SetState(JczwAchievementClaimState nextState)
        {
            if (state == nextState)
            {
                return;
            }

            state = nextState;
            try
            {
                StateChanged?.Invoke(nextState);
            }
            catch (Exception)
            {
                JczwLog.Warning("Achievement", "STATE_CALLBACK_FAILED");
            }
        }

        private void EnsureDependencies()
        {
            if (clientConfig == null)
            {
                clientConfig = JczwAuthManager.Instance.ClientConfig;
            }

            if (reporter == null)
            {
                reporter = new DisabledAchievementTaskReporter();
            }

            if (pendingClaimStore == null)
            {
                pendingClaimStore = new PlayerPrefsJczwPendingAchievementClaimStore();
            }
        }
    }
}
