using Microsoft.AspNetCore.Mvc.RazorPages;
using ModaFacil.Catalog;

namespace ModaFacil.Pages;

public sealed class IndexModel(CatalogService catalog) : PageModel
{
    public IReadOnlyList<PublicProductSummary> Products { get; private set; } = [];
    public IReadOnlyList<Category> Categories { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Products = (await catalog.SearchPublicProductsAsync(new CatalogFilter(), cancellationToken)).Take(8).ToList();
        Categories = await catalog.ListCategoriesAsync(activeOnly: true, cancellationToken);
    }
}
