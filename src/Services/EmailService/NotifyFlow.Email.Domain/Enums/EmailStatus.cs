namespace NotifyFlow.Email.Domain.Enums;

public enum EmailStatus
{
    Pending = 0,
    Processing = 1,
    Submitted = 2,
    Delivered = 3,
    Failed = 4,
    Unknown = 5,
    Bounced = 6,
    Deferred = 7,
    ManualReview = 8
}

public enum AttemptStatus
{
    Sending = 0,
    Succeeded = 1,
    TransientFailed = 2,
    PermanentFailed = 3,
    Ambiguous = 4,
    Recovered = 5
}
