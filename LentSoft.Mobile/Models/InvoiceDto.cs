using System.Globalization;
using System.Text.Json.Serialization;

namespace LentSoft.Mobile.Models;

public class InvoiceDto
{
    private static readonly CultureInfo EsCoCulture = new("es-CO");

    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("numeroFactura")]
    public string NumeroFactura { get; set; } = string.Empty;

    [JsonPropertyName("orderId")]
    public int OrderId { get; set; }

    [JsonPropertyName("subtotal")]
    public decimal Subtotal { get; set; }

    [JsonPropertyName("impuestos")]
    public decimal Impuestos { get; set; }

    [JsonPropertyName("total")]
    public decimal Total { get; set; }

    [JsonPropertyName("estado")]
    public string Estado { get; set; } = "Pendiente";

    [JsonPropertyName("estadoRaw")]
    public string EstadoRaw { get; set; } = "pendiente";

    [JsonPropertyName("fechaEmision")]
    public DateTime FechaEmision { get; set; }

    [JsonPropertyName("fechaPago")]
    public DateTime? FechaPago { get; set; }

    [JsonPropertyName("metodoPago")]
    public string? MetodoPago { get; set; }

    [JsonPropertyName("itemsSummary")]
    public string? ItemsSummary { get; set; }

    // ── Datos del Emisor ──
    [JsonPropertyName("emisorNombre")]
    public string? EmisorNombre { get; set; }

    [JsonPropertyName("emisorNit")]
    public string? EmisorNit { get; set; }

    [JsonPropertyName("emisorDireccion")]
    public string? EmisorDireccion { get; set; }

    [JsonPropertyName("emisorTelefono")]
    public string? EmisorTelefono { get; set; }

    [JsonPropertyName("emisorCorreo")]
    public string? EmisorCorreo { get; set; }

    // ── Datos del Cliente ──
    [JsonPropertyName("clienteNombre")]
    public string? ClienteNombre { get; set; }

    [JsonPropertyName("clienteDocumento")]
    public string? ClienteDocumento { get; set; }

    [JsonPropertyName("clienteEmail")]
    public string? ClienteEmail { get; set; }

    [JsonPropertyName("clienteTelefono")]
    public string? ClienteTelefono { get; set; }

    [JsonPropertyName("direccionEnvio")]
    public string? DireccionEnvio { get; set; }

    // ── Ítems detallados ──
    [JsonPropertyName("items")]
    public List<InvoiceItemDto> Items { get; set; } = new();

    // ── Datos DIAN ──
    [JsonPropertyName("cufe")]
    public string? Cufe { get; set; }

    [JsonPropertyName("resolucionDianNumero")]
    public string? ResolucionDianNumero { get; set; }

    [JsonPropertyName("rangoAutorizadoDesde")]
    public string? RangoAutorizadoDesde { get; set; }

    [JsonPropertyName("rangoAutorizadoHasta")]
    public string? RangoAutorizadoHasta { get; set; }

    public bool IsPagada => EstadoRaw.Equals("pagada", StringComparison.OrdinalIgnoreCase);
    public bool IsParcial => EstadoRaw.Equals("parcial", StringComparison.OrdinalIgnoreCase);
    public bool IsCancelada => EstadoRaw.Equals("cancelada", StringComparison.OrdinalIgnoreCase) || EstadoRaw.Equals("anulada", StringComparison.OrdinalIgnoreCase);

    public string BadgeBackgroundColor
    {
        get
        {
            if (IsPagada) return "#DCFCE7";
            if (IsParcial) return "#DBEAFE";
            if (IsCancelada) return "#FEE2E2";
            return "#FEF3C7";
        }
    }

    public string BadgeTextColor
    {
        get
        {
            if (IsPagada) return "#03543F";
            if (IsParcial) return "#1E40AF";
            if (IsCancelada) return "#DC2626";
            return "#D97706";
        }
    }

    public static string FormatCop(decimal valor) => "COP $" + valor.ToString("N2", EsCoCulture);

    public static string FormatFecha(DateTime? fecha)
    {
        if (!fecha.HasValue || fecha.Value == default) return "—";
        var dt = fecha.Value.Kind == DateTimeKind.Utc ? fecha.Value.ToLocalTime() : fecha.Value;
        return dt.ToString("dd/MM/yyyy HH:mm", EsCoCulture);
    }

    public string DisplaySubtotal => FormatCop(Subtotal);
    public string DisplayImpuestos => FormatCop(Impuestos);
    public string DisplayTotal => FormatCop(Total);

    public string DisplayFechaEmision => FormatFecha(FechaEmision);
    public string DisplayFecha => DisplayFechaEmision;
    public string DisplayFechaPago => FormatFecha(FechaPago);
    public bool HasFechaPago => FechaPago.HasValue && FechaPago.Value != default;

    public string DisplayOrderNumber => OrderId > 0 ? $"#ORD-{OrderId:D4}" : "—";
    public string DisplayMetodoPago => string.IsNullOrWhiteSpace(MetodoPago) ? "—" : MetodoPago!;
    public string DisplayEmisorHeader => !string.IsNullOrWhiteSpace(EmisorNombre)
        ? $"{EmisorNombre} · NIT {(string.IsNullOrWhiteSpace(EmisorNit) ? "900.123.456-7" : EmisorNit)}"
        : "LENTSOFT OPTOMETRÍA S.A.S. · NIT 900.123.456-7";

    public string DisplayClienteNombre => string.IsNullOrWhiteSpace(ClienteNombre) ? "—" : ClienteNombre!;
    public string DisplayClienteDocumento => string.IsNullOrWhiteSpace(ClienteDocumento) ? "N/A" : ClienteDocumento!;
    public bool HasClienteEmail => !string.IsNullOrWhiteSpace(ClienteEmail);
    public bool HasClienteTelefono => !string.IsNullOrWhiteSpace(ClienteTelefono);
    public bool HasDireccionEnvio => !string.IsNullOrWhiteSpace(DireccionEnvio);
    public bool HasItems => Items != null && Items.Count > 0;
    public bool HasDianInfo => !string.IsNullOrWhiteSpace(ResolucionDianNumero) || !string.IsNullOrWhiteSpace(Cufe);
    public string DisplayRangoDian => !string.IsNullOrWhiteSpace(RangoAutorizadoDesde) && !string.IsNullOrWhiteSpace(RangoAutorizadoHasta)
        ? $"{RangoAutorizadoDesde} a {RangoAutorizadoHasta}"
        : "—";
    public string DisplayCufe => string.IsNullOrWhiteSpace(Cufe)
        ? Services.LocalizationService.Instance.GetString("Invoice_PendingCufe")
        : Cufe!;

    public string DisplayRangoDianLocalized => !string.IsNullOrWhiteSpace(RangoAutorizadoDesde) && !string.IsNullOrWhiteSpace(RangoAutorizadoHasta)
        ? $"{RangoAutorizadoDesde}{Services.LocalizationService.Instance.GetString("Invoice_RangeConnector")}{RangoAutorizadoHasta}"
        : "—";

    public string EstadoDisplay
    {
        get
        {
            var loc = Services.LocalizationService.Instance;
            return (EstadoRaw ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pendiente" => loc.GetString("Status_Invoice_Pending"),
                "parcial" => loc.GetString("Status_Invoice_Partial"),
                "pagada" => loc.GetString("Status_Invoice_Paid"),
                "cancelada" => loc.GetString("Status_Invoice_Canceled"),
                "anulada" => loc.GetString("Status_Invoice_Voided"),
                "" => string.IsNullOrWhiteSpace(Estado) || Estado.Equals("Pendiente", StringComparison.OrdinalIgnoreCase)
                    ? loc.GetString("Status_Default_Pending")
                    : Estado,
                _ => !string.IsNullOrWhiteSpace(Estado) ? Estado : EstadoRaw!
            };
        }
    }
}

public class InvoiceItemDto
{
    [JsonPropertyName("producto")]
    public string Producto { get; set; } = string.Empty;

    [JsonPropertyName("cantidad")]
    public int Cantidad { get; set; }

    [JsonPropertyName("precioUnitario")]
    public decimal PrecioUnitario { get; set; }

    [JsonPropertyName("precioUnitarioBase")]
    public decimal PrecioUnitarioBase { get; set; }

    [JsonPropertyName("porcentajeIva")]
    public decimal PorcentajeIva { get; set; } = 19m;

    [JsonPropertyName("baseGravable")]
    public decimal BaseGravable { get; set; }

    [JsonPropertyName("iva")]
    public decimal Iva { get; set; }

    [JsonPropertyName("totalLinea")]
    public decimal TotalLinea { get; set; }

    public string DisplayPrecioUnitario => InvoiceDto.FormatCop(PrecioUnitarioBase > 0 ? PrecioUnitarioBase : PrecioUnitario);
    public string DisplayBaseGravable => InvoiceDto.FormatCop(BaseGravable);
    public string DisplayIva => $"({PorcentajeIva:0.#}%) {InvoiceDto.FormatCop(Iva)}";
    public string DisplayTotalLinea => InvoiceDto.FormatCop(TotalLinea);
}

public class MobileCheckoutRequestDto
{
    [JsonPropertyName("items")]
    public List<MobileCheckoutItemRequestDto> Items { get; set; } = new();

    [JsonPropertyName("numeroTarjeta")]
    public string NumeroTarjeta { get; set; } = string.Empty;

    [JsonPropertyName("nombreTarjeta")]
    public string NombreTarjeta { get; set; } = string.Empty;

    [JsonPropertyName("expiracion")]
    public string Expiracion { get; set; } = string.Empty;

    [JsonPropertyName("cvv")]
    public string Cvv { get; set; } = string.Empty;

    [JsonPropertyName("direccionEnvio")]
    public string DireccionEnvio { get; set; } = string.Empty;
}

public class MobileCheckoutItemRequestDto
{
    [JsonPropertyName("productId")]
    public int ProductId { get; set; }

    [JsonPropertyName("cantidad")]
    public int Cantidad { get; set; }
}

public class MobileCheckoutResponseDto
{
    [JsonPropertyName("orderId")]
    public int OrderId { get; set; }

    [JsonPropertyName("numeroPedido")]
    public string NumeroPedido { get; set; } = string.Empty;

    [JsonPropertyName("invoiceId")]
    public int InvoiceId { get; set; }

    [JsonPropertyName("numeroFactura")]
    public string NumeroFactura { get; set; } = string.Empty;

    [JsonPropertyName("total")]
    public decimal Total { get; set; }

    [JsonPropertyName("mensaje")]
    public string Mensaje { get; set; } = string.Empty;
}
