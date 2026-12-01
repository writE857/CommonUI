using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ade_Framework.Jczw
{
    public static class JczwAchievementStatuses
    {
        public const string Rewarded = "REWARDED";
        public const string TaskNotAvailable = "TASK_NOT_AVAILABLE";
        public const string TaskNotFound = "TASK_NOT_FOUND";
        public const string IdempotencyConflict = "IDEMPOTENCY_CONFLICT";
    }

    public enum JczwAchievementClaimState
    {
        Idle = 0,
        Claiming = 1,
        Rewarded = 2,
        TaskUnavailable = 3,
        RetryableError = 4,
        BlockingError = 5
    }

    public enum JczwAchievementFailureKind
    {
        Retryable = 0,
        TaskUnavailable = 1,
        Blocking = 2,
        Unauthorized = 3
    }

    [Serializable]
    public sealed class JczwAchievementEvent
    {
        public int TaskID;
        public string TaskType;
        public string Name;
        public string Description;
        public int TargetValue;
        public int[] RewardID;
        public int[] RewardCount;
        public int CreditsUnm;
        public bool IsReceived;

        public bool IsValid
        {
            get
            {
                return TaskID > 0
                    && !string.IsNullOrWhiteSpace(TaskType)
                    && RewardID != null
                    && RewardCount != null
                    && RewardID.Length == RewardCount.Length
                    && CreditsUnm >= 0;
            }
        }
    }

    [Serializable]
    public sealed class JczwAchievementEventsData
    {
        public long project_id;
        public string platform;
        public long user_id;
        public string timezone;
        public string server_time;
        public string data_environment;
        public JczwAchievementEvent[] events;
    }

    [Serializable]
    public sealed class JczwAchievementEventsResponse
    {
        public int code;
        public string message;
        public JczwAchievementEventsData data;
    }

    [Serializable]
    public sealed class JczwAchievementClaimRequest
    {
        public long project_id;
        public string platform;
        public long user_id;
        public int TaskID;
        public string client_event_id;
    }

    [Serializable]
    public sealed class JczwAchievementClaimResult
    {
        public string status;
        public string client_event_id;
        public int credits_awarded;
        public int coupon_balance_after;
        public JczwAchievementEvent @event;

        /// <summary>
        /// 成功领取时由服务端返回的完整任务配置。
        /// </summary>
        public JczwAchievementEvent Event
        {
            get { return @event; }
        }

        public bool IsValid(string expectedClientEventId, int expectedTaskId)
        {
            return string.Equals(status, JczwAchievementStatuses.Rewarded, StringComparison.Ordinal)
                && string.Equals(client_event_id, expectedClientEventId, StringComparison.Ordinal)
                && credits_awarded >= 0
                && coupon_balance_after >= 0
                && @event != null
                && @event.TaskID == expectedTaskId
                && @event.IsValid;
        }
    }

    [Serializable]
    public sealed class JczwAchievementClaimResponse
    {
        public int code;
        public string message;
        public string status;
        public string error;
        public JczwAchievementClaimResult data;

        public string GetBusinessStatus()
        {
            if (data != null && !string.IsNullOrWhiteSpace(data.status))
            {
                return data.status;
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                return status;
            }

            if (!string.IsNullOrWhiteSpace(error))
            {
                return error;
            }

            return message ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class JczwAchievementClaimError
    {
        public JczwAchievementClaimState state;
        public string message;
        public bool is_retryable;
        public bool requires_relogin;

        public static JczwAchievementClaimError Create(
            JczwAchievementClaimState nextState,
            string errorMessage,
            bool requiresRelogin = false)
        {
            return new JczwAchievementClaimError
            {
                state = nextState,
                message = string.IsNullOrWhiteSpace(errorMessage)
                    ? "Achievement task request failed."
                    : errorMessage,
                is_retryable = nextState == JczwAchievementClaimState.RetryableError,
                requires_relogin = requiresRelogin
            };
        }
    }

    public sealed class JczwAchievementClaimException : Exception
    {
        public JczwAchievementFailureKind FailureKind { get; private set; }

        public JczwAchievementClaimException(
            JczwAchievementFailureKind failureKind,
            string message)
            : base(string.IsNullOrWhiteSpace(message) ? "Achievement task request failed." : message)
        {
            FailureKind = failureKind;
        }
    }

    public interface IAchievementTaskReporter
    {
        Task<JczwAchievementClaimResult> ClaimAsync(
            int taskId,
            string clientEventId,
            CancellationToken cancellationToken);
    }

    public sealed class DisabledAchievementTaskReporter : IAchievementTaskReporter
    {
        public Task<JczwAchievementClaimResult> ClaimAsync(
            int taskId,
            string clientEventId,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<JczwAchievementClaimResult>();
            completion.SetException(new JczwAchievementClaimException(
                JczwAchievementFailureKind.Blocking,
                "Achievement task claiming is disabled for this build."));
            return completion.Task;
        }
    }
}
