namespace ModaFacil.Catalog;

public enum ProductStatus
{
    Draft = 0,
    Published = 1,
    Hidden = 2,
    Archived = 3
}

public static class ProductStatusExtensions
{
    public static string ToDisplayName(this ProductStatus status) => status switch
    {
        ProductStatus.Draft => "Rascunho",
        ProductStatus.Published => "Publicado",
        ProductStatus.Hidden => "Oculto",
        ProductStatus.Archived => "Arquivado",
        _ => status.ToString()
    };
}
