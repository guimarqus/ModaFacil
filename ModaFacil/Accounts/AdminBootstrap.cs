using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;

namespace ModaFacil.Accounts;

public static class AdminBootstrap
{
    public static async Task RunAsync(IServiceProvider services)
    {
        var email = Environment.GetEnvironmentVariable("MODAFACIL_BOOTSTRAP_EMAIL");
        var password = Environment.GetEnvironmentVariable("MODAFACIL_BOOTSTRAP_PASSWORD");
        var phone = Environment.GetEnvironmentVariable("MODAFACIL_BOOTSTRAP_PHONE");
        var displayName = Environment.GetEnvironmentVariable("MODAFACIL_BOOTSTRAP_NAME");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(displayName))
            throw new InvalidOperationException("Configure as quatro variáveis MODAFACIL_BOOTSTRAP_* fora do repositório.");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ModaFacilDbContext>();
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (await users.GetUsersInRoleAsync(AccountRoles.Admin) is { Count: > 0 })
            throw new InvalidOperationException("O administrador inicial já existe.");
        if (await users.FindByEmailAsync(email) is not null)
            throw new InvalidOperationException("O e-mail informado já pertence a uma conta.");

        foreach (var roleName in new[] { AccountRoles.Customer, AccountRoles.Admin })
        {
            if (await roles.RoleExistsAsync(roleName)) continue;
            var roleResult = await roles.CreateAsync(new IdentityRole(roleName));
            if (!roleResult.Succeeded)
                throw new InvalidOperationException($"Falha ao criar o papel {roleName}.");
        }

        var admin = new ApplicationUser
        {
            UserName = email.Trim(), Email = email.Trim(), EmailConfirmed = true,
            PhoneNumber = phone.Trim(), DisplayName = displayName.Trim()
        };
        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
            throw new InvalidOperationException("Não foi possível criar o administrador: " +
                string.Join(", ", result.Errors.Select(x => x.Code)));
        result = await users.AddToRoleAsync(admin, AccountRoles.Admin);
        if (!result.Succeeded)
            throw new InvalidOperationException("Não foi possível atribuir o papel Admin.");
        if (transaction is not null)
            await transaction.CommitAsync();
    }
}
