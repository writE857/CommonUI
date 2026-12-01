using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;

namespace Ade_Framework.Jczw
{
    public sealed class JczwDirectAchievementTaskReporter : IAchievementTaskReporter
    {
        private readonly JczwClientConfig clientConfig;
        private readonly JczwApiClient apiClient;
        private readonly Func<JczwSession> sessionProvider;

        public JczwDirectAchievementTaskReporter(
            JczwClientConfig config,
            JczwApiClient client,
            Func<JczwSession> getSession)
        {
            clientConfig = config ?? throw new ArgumentNullException(nameof(config));
            apiClient = client ?? throw new ArgumentNullException(nameof(client));
            sessionProvider = getSession ?? throw new ArgumentNullException(nameof(getSession));
        }

        public Task<JczwAchievementClaimResult> ClaimAsync(
            int taskId,
            string clientEventId,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<JczwAchievementClaimResult>();
            if (cancellationToken.IsCancellationRequested)
            {
                completion.SetCanceled();
                return completion.Task;
            }

            if (taskId <= 0 || string.IsNullOrEmpty(clientEventId) || clientEventId.Length > 64)
            {
                completion.SetException(new JczwAchievementClaimException(
                    JczwAchievementFailureKind.Blocking,
                    "TaskID or client_event_id is invalid."));
                return completion.Task;
            }

            JczwSession session = sessionProvider();
            if (session == null || !session.IsUsableFor(clientConfig))
            {
                completion.SetException(new JczwAchievementClaimException(
                    JczwAchievementFailureKind.Unauthorized,
                    "JCZW session must be refreshed before claiming the task."));
                return completion.Task;
            }

            apiClient.StartCoroutine(ClaimCoroutine(
                session,
                taskId,
                clientEventId,
                completion,
                cancellationToken));
            return completion.Task;
        }

        private IEnumerator ClaimCoroutine(
            JczwSession session,
            int taskId,
            string clientEventId,
            TaskCompletionSource<JczwAchievementClaimResult> completion,
            CancellationToken cancellationToken)
        {
            JczwAchievementClaimResult result = null;
            JczwApiError error = null;
            yield return apiClient.ClaimAchievementTask(
                clientConfig,
                session,
                taskId,
                clientEventId,
                value => result = value,
                value => error = value);

            if (cancellationToken.IsCancellationRequested)
            {
                completion.TrySetCanceled();
                yield break;
            }

            if (result != null)
            {
                completion.TrySetResult(result);
                yield break;
            }

            completion.TrySetException(CreateException(error));
        }

        private static JczwAchievementClaimException CreateException(JczwApiError error)
        {
            if (error == null || error.isNetworkError || error.httpStatusCode == 0L || error.httpStatusCode >= 500L)
            {
                return new JczwAchievementClaimException(
                    JczwAchievementFailureKind.Retryable,
                    "Achievement task request failed temporarily.");
            }

            if (error.httpStatusCode == 401L)
            {
                return new JczwAchievementClaimException(
                    JczwAchievementFailureKind.Unauthorized,
                    "JCZW session is unauthorized and must be refreshed.");
            }

            if (string.Equals(error.businessStatus, JczwAchievementStatuses.TaskNotAvailable, StringComparison.Ordinal)
                || string.Equals(error.businessStatus, JczwAchievementStatuses.TaskNotFound, StringComparison.Ordinal))
            {
                return new JczwAchievementClaimException(
                    JczwAchievementFailureKind.TaskUnavailable,
                    "The achievement task is no longer available.");
            }

            return new JczwAchievementClaimException(
                JczwAchievementFailureKind.Blocking,
                string.Equals(error.businessStatus, JczwAchievementStatuses.IdempotencyConflict, StringComparison.Ordinal)
                    ? "The client event ID conflicts with another task."
                    : "Achievement task request was rejected by the server.");
        }
    }
}
