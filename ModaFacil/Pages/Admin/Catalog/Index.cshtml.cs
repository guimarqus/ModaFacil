using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Catalog;

namespace ModaFacil.Pages.Admin.Catalog;

[Authorize(Policy = "AdminOnly")]
public sealed class IndexModel(CatalogService catalog) : PageModel
{
    public IReadOnlyList<Category> Categories { get; private set; } = [];
    public IReadOnlyList<Product> Products { get; private set; } = [];

    [BindProperty] public string? NewCategoryName { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Categories = await catalog.ListCategoriesAsync(activeOnly: false, cancellationToken);
        Products = await catalog.ListProductsForAdminAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateCategoryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await catalog.CreateCategoryAsync(NewCategoryName ?? string.Empty, cancellationToken);
            return RedirectToPage();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await OnGetAsync(cancellationToken);
            return Page();
        }
    }
}
