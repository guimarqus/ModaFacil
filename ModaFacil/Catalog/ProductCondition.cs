namespace ModaFacil.Catalog;

public enum ProductCondition
{
    NovoComEtiqueta = 1,
    NovoSemEtiqueta = 2,
    Excelente = 3,
    Bom = 4,
    ComMarcasDeUso = 5
}

public static class ProductConditionExtensions
{
    public static string ToDisplayName(this ProductCondition condition) => condition switch
    {
        ProductCondition.NovoComEtiqueta => "Novo com etiqueta",
        ProductCondition.NovoSemEtiqueta => "Novo sem etiqueta",
        ProductCondition.Excelente => "Excelente",
        ProductCondition.Bom => "Bom",
        ProductCondition.ComMarcasDeUso => "Com marcas de uso",
        _ => condition.ToString()
    };
}
