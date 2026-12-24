using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Accounts;
using ModaFacil.Catalog;

namespace ModaFacil.Pages.Admin.Catalog;

[Authorize(Policy = "AdminOnly")]
public sealed class EditModel(CatalogService catalog, UserManager<ApplicationUser> users) : PageModel
{
    public IReadOnlyList<Category> Categories { get; private set; } = [];
    public Product? ExistingProduct { get; private set; }

    [BindProperty] public ProductInput Input { get; set; } = new();
    [BindProperty] public string? NewVariantSize { get; set; }
    [BindProperty] public string? NewVariantColor { get; set; }
    [BindProperty] public int NewVariantStock { get; set; } = 1;
    [BindProperty] public IFormFile? Upload { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken cancellationToken)
    {
        Categories = await catalog.ListCategoriesAsync(activeOnly: false, cancellationToken);
        if (id is not { } productId) return Page();

        ExistingProduct = await catalog.GetProductForAdminAsync(productId, cancellationToken);
        if (ExistingProduct is null) return NotFound();

        Input = new ProductInput
        {
            Title = ExistingProduct.Title,
            Description = ExistingProduct.Description,
            BrandName = ExistingProduct.BrandName,
            CategoryId = ExistingProduct.CategoryId,
            Condition = ExistingProduct.Condition,
            UnitPrice = ExistingProduct.UnitPrice
        };
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(Guid? id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }

        try
        {
            if (id is { } productId)
            {
                await catalog.UpdateProductAsync(productId, new UpdateProductRequest(
                    Input.Title, Input.Description, Input.BrandName, Input.CategoryId, Input.Condition, Input.UnitPrice),
                    cancellationToken);
                return RedirectToPage(new { id = productId });
            }

            var adminId = users.GetUserId(User) ?? throw new InvalidOperationException("Usuário não autenticado.");
            var created = await catalog.CreateProductAsync(new CreateProductRequest(
                Input.Title, Input.Description, Input.BrandName, Input.CategoryId, Input.Condition, Input.UnitPrice, adminId),
                cancellationToken);
            return RedirectToPage(new { id = created.Id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostSetStatusAsync(Guid id, ProductStatus status, CancellationToken cancellationToken)
    {
        try
        {
            await catalog.SetProductStatusAsync(id, status, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostAddVariantAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await catalog.AddVariantAsync(id, NewVariantSize ?? "", NewVariantColor ?? "", NewVariantStock, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostUpdateVariantStockAsync(Guid id, Guid variantId, int onHandQuantity, CancellationToken cancellationToken)
    {
        try
        {
            await catalog.UpdateVariantStockAsync(variantId, onHandQuantity, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostUploadImageAsync(Guid id, CancellationToken cancellationToken)
    {
        if (Upload is null || Upload.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "Selecione uma imagem válida.");
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }

        try
        {
            await using var stream = Upload.OpenReadStream();
            await catalog.UploadImageAsync(id, Upload.FileName, Upload.ContentType, stream, cancellationToken);
            return RedirectToPage(new { id });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadContextAsync(id, cancellationToken);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostMoveImageAsync(Guid id, Guid imageId, int direction, CancellationToken cancellationToken)
    {
        await catalog.MoveImageAsync(id, imageId, direction, cancellationToken);
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken)
    {
        await catalog.DeleteImageAsync(id, imageId, cancellationToken);
        return RedirectToPage(new { id });
    }

    private async Task LoadContextAsync(Guid? id, CancellationToken cancellationToken)
    {
        Categories = await catalog.ListCategoriesAsync(activeOnly: false, cancellationToken);
        if (id is { } productId)
            ExistingProduct = await catalog.GetProductForAdminAsync(productId, cancellationToken);
    }

    public sealed class ProductInput
    {
        [Required, StringLength(140)] public string Title { get; set; } = "";
        [Required, StringLength(2000)] public string Description { get; set; } = "";
        [Required, StringLength(80)] public string BrandName { get; set; } = "";
        [Required] public Guid CategoryId { get; set; }
        [Required] public ProductCondition Condition { get; set; } = ProductCondition.Excelente;
        [Range(0, 1_000_000)] public decimal UnitPrice { get; set; }
    }
}
