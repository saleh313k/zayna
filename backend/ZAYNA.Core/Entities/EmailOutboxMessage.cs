namespace ZAYNA.Core.Entities
{
    public enum EmailOutboxStatus
    {
        Pending = 0,
        Sent = 1,
        Failed = 2
    }

    /// <summary>An email waiting to be sent (or recently sent) by the background worker.</summary>
    public class EmailOutboxMessage
    {
        public Guid Id { get; set; }
        public string ToEmail { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string HtmlBody { get; set; } = string.Empty;   // cleared once sent (holds personal data)
        public string DedupeKey { get; set; } = string.Empty;  // unique: the same email is not queued twice
        public EmailOutboxStatus Status { get; set; }
        public int Attempts { get; set; }
        public DateTime NextAttemptAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? SentAt { get; set; }
    }
}
