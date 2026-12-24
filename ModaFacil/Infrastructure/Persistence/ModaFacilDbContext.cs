using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Accounts;
using ModaFacil.Catalog;
using ModaFacil.Conversations;
using ModaFacil.Payments;
using ModaFacil.Sales;

namespace ModaFacil.Infrastructure.Persistence;

public sealed class ModaFacilDbContext(DbContextOptions<ModaFacilDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<EmailVerificationCode> EmailVerificationCodes => Set<EmailVerificationCode>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();
    public DbSet<SaleEvent> SaleEvents => Set<SaleEvent>();
    public DbSet<SaleAftercareRequest> SaleAftercareRequests => Set<SaleAftercareRequest>();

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

        builder.Entity<Conversation>(conversation =>
        {
            conversation.HasKey(x => x.Id);
            conversation.Property(x => x.CustomerId).HasMaxLength(128).IsRequired();
            conversation.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            conversation.HasIndex(x => new { x.ProductId, x.CustomerId }).IsUnique();
            conversation.HasIndex(x => x.LastMessageAtUtc);
        });

        builder.Entity<Message>(message =>
        {
            message.HasKey(x => x.Id);
            message.Property(x => x.SenderUserId).HasMaxLength(128).IsRequired();
            message.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            message.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
            message.HasIndex(x => new { x.ConversationId, x.CreatedAtUtc });
        });

        builder.Entity<Offer>(offer =>
        {
            offer.HasKey(x => x.Id);
            offer.Property(x => x.CustomerId).HasMaxLength(128).IsRequired();
            offer.Property(x => x.DecidedByAdminId).HasMaxLength(128);
            offer.Property(x => x.ProposedUnitPrice).HasPrecision(12, 2);
            offer.Property(x => x.AcceptedUnitPrice).HasPrecision(12, 2);
            offer.Property(x => x.Version).IsConcurrencyToken();
            offer.HasOne(x => x.Conversation).WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
            offer.HasOne(x => x.ProductVariant).WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
            offer.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            offer.HasIndex(x => new { x.CustomerId, x.CreatedAtUtc });
            offer.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Offers_Quantity_Positive", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_Offers_ProposedPrice_Positive", "\"ProposedUnitPrice\" > 0");
            });
        });

        builder.Entity<Sale>(sale =>
        {
            sale.HasKey(x => x.Id);
            sale.Property(x => x.OrderNumber).HasMaxLength(32).IsRequired();
            sale.Property(x => x.CustomerId).HasMaxLength(128).IsRequired();
            sale.Property(x => x.MeetingLocation).HasMaxLength(240);
            sale.Property(x => x.AcceptedUnitPrice).HasPrecision(12, 2);
            sale.Property(x => x.TotalAmount).HasPrecision(12, 2);
            sale.HasIndex(x => x.OrderNumber).IsUnique();
            sale.HasIndex(x => x.OfferId).IsUnique();
            sale.HasOne(x => x.Offer).WithOne().HasForeignKey<Sale>(x => x.OfferId).OnDelete(DeleteBehavior.Restrict);
            sale.HasOne(x => x.ProductVariant).WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
            sale.HasOne(x => x.Reservation).WithOne(x => x.Sale).HasForeignKey<Reservation>(x => x.SaleId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Reservation>(reservation =>
        {
            reservation.HasKey(x => x.Id);
            reservation.Property(x => x.ReleasedByAdminId).HasMaxLength(128);
            reservation.Property(x => x.ReleaseReason).HasMaxLength(300);
            reservation.Property(x => x.Version).IsConcurrencyToken();
            reservation.HasIndex(x => x.SaleId).IsUnique();
            reservation.HasIndex(x => new { x.Status, x.ExpiresAtUtc });
            reservation.HasOne(x => x.ProductVariant).WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
            reservation.ToTable(t => t.HasCheckConstraint("CK_Reservations_Quantity_Positive", "\"Quantity\" > 0"));
        });

        builder.Entity<PaymentRecord>(payment =>
        {
            payment.HasKey(x => x.Id);
            payment.Property(x => x.Amount).HasPrecision(12, 2);
            payment.Property(x => x.Method).HasMaxLength(60);
            payment.Property(x => x.ExternalReference).HasMaxLength(120);
            payment.Property(x => x.RecordedByAdminId).HasMaxLength(128).IsRequired();
            payment.Property(x => x.RefundRecordedByAdminId).HasMaxLength(128);
            payment.Property(x => x.RefundReference).HasMaxLength(120);
            payment.Property(x => x.Version).IsConcurrencyToken();
            payment.HasOne(x => x.Sale).WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
            payment.HasIndex(x => x.SaleId).IsUnique();
            payment.ToTable(t => t.HasCheckConstraint("CK_PaymentRecords_Amount_Positive", "\"Amount\" > 0"));
        });

        builder.Entity<SaleEvent>(saleEvent =>
        {
            saleEvent.HasKey(x => x.Id);
            saleEvent.Property(x => x.Type).HasMaxLength(48).IsRequired();
            saleEvent.Property(x => x.ActorUserId).HasMaxLength(128).IsRequired();
            saleEvent.Property(x => x.Details).HasMaxLength(1000);
            saleEvent.HasOne(x => x.Sale).WithMany(x => x.Events).HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Cascade);
            saleEvent.HasIndex(x => new { x.SaleId, x.OccurredAtUtc });
        });

        builder.Entity<SaleAftercareRequest>(request =>
        {
            request.HasKey(x => x.Id);
            request.Property(x => x.CustomerId).HasMaxLength(128).IsRequired();
            request.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            request.Property(x => x.DecidedByAdminId).HasMaxLength(128);
            request.Property(x => x.InspectedByAdminId).HasMaxLength(128);
            request.Property(x => x.InspectionNotes).HasMaxLength(1000);
            request.Property(x => x.Version).IsConcurrencyToken();
            request.HasOne(x => x.Sale).WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
            request.HasIndex(x => new { x.SaleId, x.Type }).IsUnique()
                .HasFilter("\"Status\" IN (0, 1, 3, 4)");
        });
    }
}
