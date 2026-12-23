using System.Globalization;

namespace ModaFacil.Sales;

public static class WhatsAppOrderLinkBuilder
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Build(
        string teamWhatsAppNumber,
        string orderNumber,
        string productTitle,
        decimal acceptedUnitPrice,
        string variation,
        int quantity,
        string meetingLocation)
    {
        var total = decimal.Round(acceptedUnitPrice * quantity, 2).ToString("N2", PtBr);
        var message = $"Quero realizar a compra do pedido {orderNumber}, produto {productTitle}, pelo valor de R$ {total}, tamanho/cor {variation}, quantidade {quantity}, para o local {meetingLocation}.";
        return $"https://wa.me/{teamWhatsAppNumber}?text={Uri.EscapeDataString(message)}";
    }
}
