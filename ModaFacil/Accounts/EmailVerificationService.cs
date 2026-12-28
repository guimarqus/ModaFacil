using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ModaFacil.Infrastructure.Email;
using ModaFacil.Infrastructure.Persistence;
using Npgsql;

namespace ModaFacil.Accounts;

public sealed class EmailVerificationService(
    ModaFacilDbContext db,
    UserManager<ApplicationUser> users,
    IVerificationEmailSender sender,
    TimeProvider clock,
    ILogger<EmailVerificationService> logger)
{
    public async Task<IdentityResult> RegisterAsync(
        string displayName, string email, string phone, string password,
        CancellationToken cancellationToken)
    {
        if (!await db.Roles.AnyAsync(x => x.NormalizedName == AccountRoles.Customer.ToUpperInvariant(), cancellationToken))
            throw new InvalidOperationException("O papel Customer não está configurado. Execute o bootstrap do administrador.");

        var candidate = new ApplicationUser
        {
            DisplayName = displayName.Trim(),
            UserName = email.Trim(),
            Email = email.Trim(),
            PhoneNumber = phone.Trim(),
            EmailConfirmed = false,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        var passwordErrors = new List<IdentityError>();
        foreach (var validator in users.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(users, candidate, password);
            if (!validation.Succeeded) passwordErrors.AddRange(validation.Errors);
        }
        if (passwordErrors.Count > 0)
            return IdentityResult.Failed([.. passwordErrors]);

        if (await users.FindByEmailAsync(email) is { } existing)
        {
            if (!existing.EmailConfirmed)
                await ResendAsync(email, password, cancellationToken);
            return IdentityResult.Success;
        }

        var user = candidate;
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            return result.Errors.Any(x => x.Code is "DuplicateEmail" or "DuplicateUserName")
                ? IdentityResult.Success : result;

        var roleResult = await users.AddToRoleAsync(user, AccountRoles.Customer);
        if (!roleResult.Succeeded)
            throw new InvalidOperationException("O papel Customer não está configurado. Execute o bootstrap do administrador.");

        await SendCodeForUserAsync(user, cancellationToken);
        return IdentityResult.Success;
    }

    public async Task ResendAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null || user.EmailConfirmed)
            return;
        if (await users.IsLockedOutAsync(user))
            return;
        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            return;
        }
        await users.ResetAccessFailedCountAsync(user);

        var existing = await db.EmailVerificationCodes.SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        if (existing is not null && clock.GetUtcNow().UtcDateTime < existing.SentAtUtc.AddSeconds(60))
            return;

        try
        {
            await SendCodeForUserAsync(user, cancellationToken, existing?.Version, requireExisting: existing is not null);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request replaced the code first; that code remains valid.
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request recreated the missing code row first.
        }
    }

    public async Task<bool> ConfirmAsync(string email, string code, CancellationToken cancellationToken)
    {
        if (code.Length != 6 || code.Any(c => c < '0' || c > '9'))
            return false;

        var user = await users.FindByEmailAsync(email);
        if (user is null || user.EmailConfirmed)
            return false;

        var record = await db.EmailVerificationCodes.SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        if (record is null || record.ConsumedAtUtc is not null || record.ExpiresAtUtc <= now || record.AttemptCount >= 5)
            return false;

        record.AttemptCount++;
        record.Version = Guid.NewGuid();
        var hash = Hash(record.Salt, code);
        var valid = CryptographicOperations.FixedTimeEquals(hash, record.CodeHash);
        if (valid)
        {
            record.ConsumedAtUtc = now;
            user.EmailConfirmed = true;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return valid;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private async Task SendCodeForUserAsync(
        ApplicationUser user, CancellationToken cancellationToken, Guid? expectedVersion = null, bool requireExisting = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var record = await db.EmailVerificationCodes.SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        if (requireExisting && record is null)
            return;
        if (expectedVersion is { } version
            && (record?.Version != version || now < record.SentAtUtc.AddSeconds(60)))
            return;
        string code;
        do
        {
            code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        } while (record is not null && CryptographicOperations.FixedTimeEquals(Hash(record.Salt, code), record.CodeHash));
        var salt = RandomNumberGenerator.GetBytes(16);
        if (record is null)
        {
            record = new EmailVerificationCode { UserId = user.Id, Salt = salt, CodeHash = Hash(salt, code) };
            db.EmailVerificationCodes.Add(record);
        }
        else
        {
            record.Salt = salt;
            record.CodeHash = Hash(salt, code);
            record.Version = Guid.NewGuid();
        }

        record.SentAtUtc = now;
        record.ExpiresAtUtc = now.AddMinutes(10);
        record.AttemptCount = 0;
        record.ConsumedAtUtc = null;
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await sender.SendCodeAsync(user.Email!, code, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            record.SentAtUtc = now.AddSeconds(-60);
            record.ExpiresAtUtc = now;
            record.Version = Guid.NewGuid();
            await db.SaveChangesAsync(cancellationToken);
            logger.LogError("Falha ao enviar código de confirmação.");
        }
    }

    private static byte[] Hash(byte[] salt, string code)
    {
        var codeBytes = Encoding.UTF8.GetBytes(code);
        var input = new byte[salt.Length + codeBytes.Length];
        salt.CopyTo(input, 0);
        codeBytes.CopyTo(input, salt.Length);
        return SHA256.HashData(input);
    }
}
