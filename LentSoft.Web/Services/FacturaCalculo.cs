using System.Globalization;

namespace LentSoft.Web.Services;

public static class FacturaCalculo
{
    public record LineaDesglose(decimal TotalLinea, decimal BaseLinea, decimal IvaLinea);

    public static LineaDesglose DesglosarLinea(decimal precioUnitario, int cantidad, decimal porcentajeIva)
    {
        var totalLinea = Math.Round(precioUnitario * cantidad, 2, MidpointRounding.AwayFromZero);
        var rate = porcentajeIva >= 0 ? porcentajeIva : 19m;
        var baseLinea = rate > 0 
            ? Math.Round(totalLinea / (1m + rate / 100m), 2, MidpointRounding.AwayFromZero) 
            : totalLinea;
        var ivaLinea = totalLinea - baseLinea;

        return new LineaDesglose(totalLinea, baseLinea, ivaLinea);
    }

    public static string FormatearCop(decimal valor)
    {
        return "COP $" + valor.ToString("N2", CultureInfo.GetCultureInfo("es-CO"));
    }
}
