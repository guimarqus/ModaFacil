namespace ModaFacil.Accounts;

public sealed class EmailVerificationCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string UserId { get; set; }
    public required byte[] Salt { get; set; }
    public required byte[] CodeHash { get; set; }
    public DateTime SentAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? ConsumedAtUtc { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
