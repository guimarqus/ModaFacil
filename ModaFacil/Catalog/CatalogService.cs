using System.Globalization;
using System.Data;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ModaFacil.Infrastructure.Persistence;
using ModaFacil.Infrastructure.Storage;
using ModaFacil.Sales;

namespace ModaFacil.Catalog;

public sealed record CreateProductRequest(
    string Title,
    string Description,
    string BrandName,
    Guid CategoryId,
    ProductCondition Condition,
    decimal UnitPrice,
    string CreatedByUserId);

public sealed record UpdateProductRequest(
    string Title,
    string Description,
    string BrandName,
    Guid CategoryId,
    ProductCondition Condition,
    decimal UnitPrice);

public sealed record CatalogFilter(
    string? Query = null,
    Guid? CategoryId = null,
    string? Size = null,
    string? Brand = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null);

public sealed record PublicProductSummary(
    Guid Id,
    string Title,
    string BrandName,
    string CategoryName,
    ProductCondition Condition,
    decimal UnitPrice,
    Guid? CoverImageId,
    int AvailableQuantity,
    Guid? SecondaryImageId = null,
    IReadOnlyList<string>? AvailableSizes = null);

public sealed record PublicProductImage(Guid Id, int SortOrder, string ContentType);

public sealed record PublicProductVariant(Guid Id, string Size, string Color, int AvailableQuantity);

public sealed record PublicProductDetail(
    Guid Id,
    string Title,
    string Description,
    string BrandName,
    Guid CategoryId,
    string CategoryName,
    ProductCondition Condition,
    decimal UnitPrice,
    IReadOnlyList<PublicProductImage> Images,
    IReadOnlyList<PublicProductVariant> Variants);

public sealed class CatalogService(
    ModaFacilDbContext db,
    IProductImageStorage storage,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(bool activeOnly, CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking();
        if (activeOnly) query = query.Where(x => x.IsActive);
        return await query.OrderBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<Category> CreateCategoryAsync(string name, CancellationToken cancellationToken)
    {
        var trimmed = RequireText(name, nameof(name), 80);
        var slug = ToSlug(trimmed);
        if (await db.Categories.AnyAsync(x => x.Slug == slug, cancellationToken))
            throw new InvalidOperationException("Já existe uma categoria com esse nome.");

        var now = clock.GetUtcNow().UtcDateTime;
        var category = new Category { Name = trimmed, Slug = slug, IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        return category;
    }

    public async Task UpdateCategoryAsync(Guid id, string name, bool isActive, CancellationToken cancellationToken)
    {
        var category = await db.Categories.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Categoria não encontrada.");
        var trimmed = RequireText(name, nameof(name), 80);
        var slug = ToSlug(trimmed);
        if (await db.Categories.AnyAsync(x => x.Slug == slug && x.Id != id, cancellationToken))
            throw new InvalidOperationException("Já existe outra categoria com esse nome.");

        category.Name = trimmed;
        category.Slug = slug;
        category.IsActive = isActive;
        category.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Product> CreateProductAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var title = RequireText(request.Title, nameof(request.Title), 140);
        var description = RequireText(request.Description, nameof(request.Description), 2000);
        var brand = RequireText(request.BrandName, nameof(request.BrandName), 80);
        ValidatePriceAndCondition(request.UnitPrice, request.Condition);
        if (!await db.Categories.AnyAsync(x => x.Id == request.CategoryId, cancellationToken))
            throw new InvalidOperationException("Categoria inválida.");

        var now = clock.GetUtcNow().UtcDateTime;
        var product = new Product
        {
            Title = title,
            Description = description,
            BrandName = brand,
            CategoryId = request.CategoryId,
            Condition = request.Condition,
            UnitPrice = decimal.Round(request.UnitPrice, 2),
            Status = ProductStatus.Draft,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            CreatedByUserId = RequireText(request.CreatedByUserId, nameof(request.CreatedByUserId), 128)
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
        return product;
    }

    public async Task UpdateProductAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var productQuery = db.Database.IsRelational()
            ? db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {id} FOR UPDATE")
            : db.Products;
        var product = await productQuery.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Produto não encontrado.");
        ValidatePriceAndCondition(request.UnitPrice, request.Condition);
        if (!await db.Categories.AnyAsync(x => x.Id == request.CategoryId, cancellationToken))
            throw new InvalidOperationException("Categoria inválida.");

        var newPrice = decimal.Round(request.UnitPrice, 2);
        if (newPrice != product.UnitPrice)
        {
            var hasPendingOffer = await db.Offers.AnyAsync(
                x => x.ProductVariant != null
                    && x.ProductVariant.ProductId == id
                    && x.Status == OfferStatus.Pending,
                cancellationToken);
            var hasActiveReservation = await db.Reservations.AnyAsync(
                x => x.ProductVariant != null
                    && x.ProductVariant.ProductId == id
                    && x.Status == ReservationStatus.Active,
                cancellationToken);
            if (hasPendingOffer || hasActiveReservation)
                throw new InvalidOperationException("Não é possível alterar o preço enquanto houver oferta ou reserva ativa.");
        }

        product.Title = RequireText(request.Title, nameof(request.Title), 140);
        product.Description = RequireText(request.Description, nameof(request.Description), 2000);
        product.BrandName = RequireText(request.BrandName, nameof(request.BrandName), 80);
        product.CategoryId = request.CategoryId;
        product.Condition = request.Condition;
        product.UnitPrice = newPrice;
        product.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
    }

    public async Task SetProductStatusAsync(Guid id, ProductStatus status, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));

        var product = await db.Products
            .Include(x => x.Variants)
            .Include(x => x.Images)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Produto não encontrado.");

        if (status == ProductStatus.Published)
        {
            if (product.Variants.Count == 0)
                throw new InvalidOperationException("Adicione ao menos uma variação de tamanho e cor antes de publicar.");
            if (product.Images.Count == 0)
                throw new InvalidOperationException("Adicione ao menos uma foto antes de publicar.");
            product.PublishedAtUtc ??= clock.GetUtcNow().UtcDateTime;
        }

        product.Status = status;
        product.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProductVariant> AddVariantAsync(
        Guid productId, string size, string color, int onHandQuantity, CancellationToken cancellationToken)
    {
        if (onHandQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(onHandQuantity), "O estoque não pode ser negativo.");

        var normalizedSize = RequireText(size, nameof(size), 32).ToUpperInvariant();
        var normalizedColor = NormalizeColor(RequireText(color, nameof(color), 40));

        if (!await db.Products.AnyAsync(x => x.Id == productId, cancellationToken))
            throw new InvalidOperationException("Produto não encontrado.");

        var duplicate = await db.ProductVariants.AnyAsync(
            x => x.ProductId == productId && x.Size == normalizedSize && x.Color == normalizedColor, cancellationToken);
        if (duplicate)
            throw new InvalidOperationException("Já existe uma variação com este tamanho e cor neste anúncio.");

        var variant = new ProductVariant
        {
            ProductId = productId,
            Size = normalizedSize,
            Color = normalizedColor,
            OnHandQuantity = onHandQuantity,
            ReservedQuantity = 0
        };
        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync(cancellationToken);
        return variant;
    }

    public async Task UpdateVariantStockAsync(Guid variantId, int onHandQuantity, CancellationToken cancellationToken)
    {
        if (onHandQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(onHandQuantity), "O estoque não pode ser negativo.");

        var variant = await db.ProductVariants.SingleOrDefaultAsync(x => x.Id == variantId, cancellationToken)
            ?? throw new InvalidOperationException("Variação não encontrada.");
        if (onHandQuantity < variant.ReservedQuantity)
            throw new InvalidOperationException("O estoque físico não pode ser menor que a quantidade reservada.");

        variant.OnHandQuantity = onHandQuantity;
        variant.Version = Guid.NewGuid();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProductImage> UploadImageAsync(
        Guid productId, string fileName, string contentType, Stream content, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;
        var product = await db.Products.Include(x => x.Images)
            .SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new InvalidOperationException("Produto não encontrado.");

        if (product.Images.Count >= ImageFileValidator.MaxImagesPerProduct)
            throw new InvalidOperationException($"O anúncio já atingiu o limite de {ImageFileValidator.MaxImagesPerProduct} fotos.");

        var bytes = await ReadBoundedAsync(content, ImageFileValidator.MaxSizeBytes + 1, cancellationToken);
        var validation = ImageFileValidator.Validate(fileName, contentType, bytes);
        if (!validation.IsValid)
            throw new InvalidOperationException(validation.Error);

        using var buffer = new MemoryStream(bytes, writable: false);
        var key = await storage.SaveAsync(buffer, validation.Extension!, cancellationToken);
        var image = new ProductImage
        {
            ProductId = productId,
            StorageKey = key,
            SortOrder = product.Images.Count,
            ContentType = validation.ContentType!,
            SizeBytes = bytes.Length,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.ProductImages.Add(image);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return image;
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    public async Task DeleteImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        var images = await db.ProductImages
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);
        var target = images.SingleOrDefault(x => x.Id == imageId)
            ?? throw new InvalidOperationException("Imagem não encontrada.");

        db.ProductImages.Remove(target);
        images.Remove(target);
        for (var i = 0; i < images.Count; i++)
            images[i].SortOrder = i;

        await db.SaveChangesAsync(cancellationToken);
        await storage.DeleteAsync(target.StorageKey, cancellationToken);
    }

    public async Task MoveImageAsync(Guid productId, Guid imageId, int direction, CancellationToken cancellationToken)
    {
        var images = await db.ProductImages
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);
        var index = images.FindIndex(x => x.Id == imageId);
        if (index < 0)
            throw new InvalidOperationException("Imagem não encontrada.");
        var swapWith = index + Math.Sign(direction);
        if (swapWith < 0 || swapWith >= images.Count)
            return;

        (images[index], images[swapWith]) = (images[swapWith], images[index]);
        for (var i = 0; i < images.Count; i++)
            images[i].SortOrder = i;

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> ListProductsForAdminAsync(CancellationToken cancellationToken)
        => await db.Products.AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Variants)
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .OrderByDescending(x => x.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<Product?> GetProductForAdminAsync(Guid id, CancellationToken cancellationToken)
        => await db.Products.AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Variants.OrderBy(v => v.Size).ThenBy(v => v.Color))
            .Include(x => x.Images.OrderBy(i => i.SortOrder))
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PublicProductSummary>> SearchPublicProductsAsync(
        CatalogFilter filter, CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking()
            .Where(x => x.Status == ProductStatus.Published && x.Category != null && x.Category.IsActive
                && x.Variants.Any(v => v.OnHandQuantity > v.ReservedQuantity));

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();
            query = query.Where(p => p.Title.ToLower().Contains(term)
                || p.Description.ToLower().Contains(term) || p.BrandName.ToLower().Contains(term));
        }

        if (filter.CategoryId is { } categoryId)
            query = query.Where(p => p.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(filter.Size))
        {
            var size = filter.Size.Trim().ToUpperInvariant();
            query = query.Where(p => p.Variants.Any(v => v.OnHandQuantity > v.ReservedQuantity && v.Size == size));
        }
        if (!string.IsNullOrWhiteSpace(filter.Brand))
        {
            var brand = filter.Brand.Trim().ToLowerInvariant();
            query = query.Where(p => p.BrandName.ToLower() == brand);
        }
        if (filter.MinPrice is { } minPrice)
            query = query.Where(p => p.UnitPrice >= minPrice);
        if (filter.MaxPrice is { } maxPrice)
            query = query.Where(p => p.UnitPrice <= maxPrice);

        return await query
            .OrderByDescending(p => p.PublishedAtUtc ?? p.CreatedAtUtc)
            .Select(p => new PublicProductSummary(
                p.Id,
                p.Title,
                p.BrandName,
                p.Category!.Name,
                p.Condition,
                p.UnitPrice,
                p.Images.OrderBy(i => i.SortOrder).Select(i => (Guid?)i.Id).FirstOrDefault(),
                p.Variants.Sum(v => v.OnHandQuantity - v.ReservedQuantity),
                p.Images.OrderBy(i => i.SortOrder).Skip(1).Select(i => (Guid?)i.Id).FirstOrDefault(),
                p.Variants.Where(v => v.OnHandQuantity > v.ReservedQuantity)
                    .Select(v => v.Size).Distinct().OrderBy(size => size).ToArray()))
            .ToListAsync(cancellationToken);
    }

    public async Task<PublicProductDetail?> GetPublicProductAsync(Guid id, CancellationToken cancellationToken)
    {
        var p = await db.Products.AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Variants)
            .Include(x => x.Images)
            .SingleOrDefaultAsync(x => x.Id == id && x.Status == ProductStatus.Published, cancellationToken);
        if (p is null || p.Category is null || !p.Category.IsActive)
            return null;

        return new PublicProductDetail(
            p.Id,
            p.Title,
            p.Description,
            p.BrandName,
            p.CategoryId,
            p.Category.Name,
            p.Condition,
            p.UnitPrice,
            p.Images.OrderBy(i => i.SortOrder).Select(i => new PublicProductImage(i.Id, i.SortOrder, i.ContentType)).ToList(),
            p.Variants.OrderBy(v => v.Size).ThenBy(v => v.Color)
                .Select(v => new PublicProductVariant(v.Id, v.Size, v.Color, v.AvailableQuantity)).ToList());
    }

    public async Task<(Stream Stream, string ContentType)?> OpenPublicImageAsync(Guid imageId, CancellationToken cancellationToken)
    {
        var image = await db.ProductImages.AsNoTracking()
            .Include(x => x.Product)
            .SingleOrDefaultAsync(x => x.Id == imageId, cancellationToken);
        if (image?.Product is null || image.Product.Status != ProductStatus.Published)
            return null;

        var stream = await storage.OpenReadAsync(image.StorageKey, cancellationToken);
        return stream is null ? null : (stream, image.ContentType);
    }

    public async Task<(Stream Stream, string ContentType)?> OpenAdminImageAsync(Guid imageId, CancellationToken cancellationToken)
    {
        var image = await db.ProductImages.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == imageId, cancellationToken);
        if (image is null)
            return null;

        var stream = await storage.OpenReadAsync(image.StorageKey, cancellationToken);
        return stream is null ? null : (stream, image.ContentType);
    }

    private static void ValidatePriceAndCondition(decimal unitPrice, ProductCondition condition)
    {
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "O preço não pode ser negativo.");
        if (!Enum.IsDefined(condition))
            throw new ArgumentOutOfRangeException(nameof(condition), "Estado de conservação inválido.");
    }

    private static string RequireText(string value, string paramName, int maxLength)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new ArgumentException("Campo obrigatório.", paramName);
        if (trimmed.Length > maxLength)
            throw new ArgumentException($"Máximo de {maxLength} caracteres.", paramName);
        return trimmed;
    }

    private static string NormalizeColor(string color)
    {
        var lower = color.ToLowerInvariant();
        return char.ToUpperInvariant(lower[0]) + lower[1..];
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream stream, long maxBytes, CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > maxBytes)
                throw new InvalidOperationException("A imagem excede o limite de 8 MB.");
            await ms.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        return ms.ToArray();
    }

    public static string ToSlug(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        var prevDash = false;
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
                prevDash = false;
            }
            else if (!prevDash && sb.Length > 0)
            {
                sb.Append('-');
                prevDash = true;
            }
        }
        return sb.ToString().TrimEnd('-');
    }
}
