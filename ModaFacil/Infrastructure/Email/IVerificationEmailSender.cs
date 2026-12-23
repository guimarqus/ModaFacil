namespace ModaFacil.Infrastructure.Email;

public interface IVerificationEmailSender
{
    Task SendCodeAsync(string email, string code, CancellationToken cancellationToken);
}
