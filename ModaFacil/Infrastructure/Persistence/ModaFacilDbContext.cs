using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Accounts;

namespace ModaFacil.Infrastructure.Persistence;

public sealed class ModaFacilDbContext(DbContextOptions<ModaFacilDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<EmailVerificationCode> EmailVerificationCodes => Set<EmailVerificationCode>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            user.Property(x => x.PhoneNumber).HasMaxLength(32).IsRequired();
        });

        builder.Entity<EmailVerificationCode>(code =>
        {
            code.HasKey(x => x.Id);
            code.HasIndex(x => x.UserId).IsUnique();
            code.HasOne<ApplicationUser>().WithOne().HasForeignKey<EmailVerificationCode>(x => x.UserId);
            code.Property(x => x.Salt).IsRequired();
            code.Property(x => x.CodeHash).IsRequired();
            code.Property(x => x.Version).IsConcurrencyToken();
        });
    }
}
