using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Accounts;
using ModaFacil.Catalog;

namespace ModaFacil.Infrastructure.Persistence;

public sealed class ModaFacilDbContext(DbContextOptions<ModaFacilDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<EmailVerificationCode> EmailVerificationCodes => Set<EmailVerificationCode>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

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

        builder.Entity<Category>(category =>
        {
            category.HasKey(x => x.Id);
            category.Property(x => x.Name).HasMaxLength(80).IsRequired();
            category.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            category.HasIndex(x => x.Slug).IsUnique();
        });

        builder.Entity<Product>(product =>
        {
            product.HasKey(x => x.Id);
            product.Property(x => x.Title).HasMaxLength(140).IsRequired();
            product.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            product.Property(x => x.BrandName).HasMaxLength(80).IsRequired();
            product.Property(x => x.UnitPrice).HasPrecision(12, 2);
            product.Property(x => x.CreatedByUserId).HasMaxLength(128).IsRequired();
            product.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            product.HasIndex(x => new { x.Status, x.CategoryId, x.UnitPrice });
            product.HasIndex(x => x.BrandName);
            product.ToTable(t => t.HasCheckConstraint("CK_Products_UnitPrice_NonNegative", "\"UnitPrice\" >= 0"));
        });

        builder.Entity<ProductVariant>(variant =>
        {
            variant.HasKey(x => x.Id);
            variant.Property(x => x.Size).HasMaxLength(32).IsRequired();
            variant.Property(x => x.Color).HasMaxLength(40).IsRequired();
            variant.Property(x => x.Version).IsConcurrencyToken();
            variant.HasOne(x => x.Product).WithMany(x => x.Variants).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            variant.HasIndex(x => new { x.ProductId, x.Size, x.Color }).IsUnique();
            variant.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ProductVariants_OnHand_NonNegative", "\"OnHandQuantity\" >= 0");
                t.HasCheckConstraint("CK_ProductVariants_Reserved_NonNegative", "\"ReservedQuantity\" >= 0");
                t.HasCheckConstraint("CK_ProductVariants_Reserved_Lte_OnHand", "\"ReservedQuantity\" <= \"OnHandQuantity\"");
            });
        });

        builder.Entity<ProductImage>(image =>
        {
            image.HasKey(x => x.Id);
            image.Property(x => x.StorageKey).HasMaxLength(128).IsRequired();
            image.Property(x => x.ContentType).HasMaxLength(32).IsRequired();
            image.HasOne(x => x.Product).WithMany(x => x.Images).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            image.HasIndex(x => x.StorageKey).IsUnique();
            image.HasIndex(x => new { x.ProductId, x.SortOrder }).IsUnique();
            image.ToTable(t => t.HasCheckConstraint("CK_ProductImages_SizeBytes_Range", "\"SizeBytes\" > 0 AND \"SizeBytes\" <= 8388608"));
        });
    }
}
