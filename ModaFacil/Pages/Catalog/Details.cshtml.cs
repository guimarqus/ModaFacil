using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Catalog;

namespace ModaFacil.Pages.Catalog;

public sealed class DetailsModel(CatalogService catalog) : PageModel
{
    public PublicProductDetail Product { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await catalog.GetPublicProductAsync(id, cancellationToken);
        if (product is null) return NotFound();
        Product = product;
        return Page();
    }
}
