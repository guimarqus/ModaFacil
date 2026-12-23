namespace ModaFacil.Infrastructure.Email;

public sealed class LocalVerificationEmailSender : IVerificationEmailSender
{
    private readonly string _outboxDirectory = Path.Combine(Path.GetTempPath(), "ModaFacil", "EmailOutbox");

    public async Task SendCodeAsync(string email, string code, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_outboxDirectory);
        var file = Path.Combine(_outboxDirectory, $"{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(file, $"Para: {email}{Environment.NewLine}Código de confirmação: {code}", cancellationToken);
    }
}
