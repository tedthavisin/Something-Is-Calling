namespace SomethingIsCalling
{
    /// <summary>How a night-shift task ended.</summary>
    public enum TaskOutcome { Succeeded, Failed, Missed }

    /// <summary>
    /// The single result a task reports. This is all the insanity and Echo systems need to know about a task.
    /// </summary>
    public readonly struct TaskResult
    {
        public readonly string TaskId;
        public readonly TaskOutcome Outcome;
        /// <summary>Plain-language cause, for logs and debugging.</summary>
        public readonly string Reason;
        /// <summary>Change to apply to insanity: positive makes The Echo more aggressive.</summary>
        public readonly float InsanityDelta;

        public TaskResult(string taskId, TaskOutcome outcome, string reason, float insanityDelta)
        {
            TaskId = taskId;
            Outcome = outcome;
            Reason = reason;
            InsanityDelta = insanityDelta;
        }

        public override string ToString() => $"{TaskId}: {Outcome} ({Reason}), insanity {InsanityDelta:+0.#;-0.#;0}";
    }
}
