using System.Globalization;
using System.Text.Json.Serialization;

namespace LentSoft.Mobile.Models;

public class OrderRecordDto
{
    private static readonly CultureInfo EsCoCulture = new("es-CO");

    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.Now;
    public string Status { get; set; } = "En Proceso";
    public string StatusRaw { get; set; } = string.Empty;
    public string? DireccionEnvio { get; set; }
    public string? MetodoPago { get; set; }
    public decimal Total { get; set; }
    public List<CartItemDto> Items { get; set; } = new();

    public string DisplayDate => (Date.Kind == DateTimeKind.Utc ? Date.ToLocalTime() : Date).ToString("dd/MM/yyyy HH:mm", EsCoCulture);

    public string DisplayTotal => "COP $" + Total.ToString("N2", EsCoCulture);

    public int ItemsCount => Items.Sum(i => i.Cantidad);

    public string ItemsSummary
    {
        get
        {
            if (Items == null || Items.Count == 0) return Services.LocalizationService.Instance.GetString("Order_NoProducts");
            return string.Join(", ", Items.Select(i => $"{i.Cantidad}x {i.Product?.Nombre}"));
        }
    }

    public string StatusDisplay
    {
        get
        {
            var loc = Services.LocalizationService.Instance;
            return (StatusRaw ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pendiente" => loc.GetString("Status_Order_Pending"),
                "procesando" => loc.GetString("Status_Order_Processing"),
                "enviado" => loc.GetString("Status_Order_Shipped"),
                "entregado" => loc.GetString("Status_Order_Delivered"),
                "cancelado" => loc.GetString("Status_Order_Canceled"),
                "pagado" => loc.GetString("Status_Order_Paid"),
                "" => string.IsNullOrWhiteSpace(Status) || Status.Equals("Pendiente", StringComparison.OrdinalIgnoreCase)
                    ? loc.GetString("Status_Order_Pending")
                    : Status.Equals("En Proceso", StringComparison.OrdinalIgnoreCase)
                        ? loc.GetString("Status_Order_Processing")
                        : Status,
                _ => !string.IsNullOrWhiteSpace(Status) ? Status : StatusRaw!
            };
        }
    }
}

public class OrderApiDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("total")]
    public decimal Total { get; set; }

    [JsonPropertyName("estado")]
    public string Estado { get; set; } = string.Empty;

    [JsonPropertyName("estadoRaw")]
    public string EstadoRaw { get; set; } = string.Empty;

    [JsonPropertyName("fechaPedido")]
    public DateTime FechaPedido { get; set; }

    [JsonPropertyName("fechaEntrega")]
    public DateTime? FechaEntrega { get; set; }

    [JsonPropertyName("direccionEnvio")]
    public string? DireccionEnvio { get; set; }

    [JsonPropertyName("metodoPagoSimulado")]
    public string? MetodoPagoSimulado { get; set; }

    [JsonPropertyName("items")]
    public List<OrderApiItemDto> Items { get; set; } = new();

    public OrderRecordDto ToRecordDto()
    {
        return new OrderRecordDto
        {
            Id = Id,
            OrderNumber = $"#ORD-{Id:D4}",
            Date = FechaPedido.Kind == DateTimeKind.Utc ? FechaPedido.ToLocalTime() : FechaPedido,
            Status = string.IsNullOrWhiteSpace(Estado) ? "Pendiente" : Estado,
            StatusRaw = EstadoRaw,
            DireccionEnvio = DireccionEnvio,
            MetodoPago = MetodoPagoSimulado,
            Total = Total,
            Items = Items.Select(i => new CartItemDto
            {
                Cantidad = i.Cantidad,
                Product = new ProductDto
                {
                    Id = i.ProductId,
                    Nombre = i.ProductoNombre,
                    ImagenUrl = i.ProductoImagen,
                    Precio = i.PrecioUnitario
                }
            }).ToList()
        };
    }
}

public class OrderApiItemDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("productId")]
    public int ProductId { get; set; }

    [JsonPropertyName("productoNombre")]
    public string ProductoNombre { get; set; } = string.Empty;

    [JsonPropertyName("productoImagen")]
    public string? ProductoImagen { get; set; }

    [JsonPropertyName("cantidad")]
    public int Cantidad { get; set; }

    [JsonPropertyName("precioUnitario")]
    public decimal PrecioUnitario { get; set; }

    [JsonPropertyName("subtotal")]
    public decimal Subtotal { get; set; }
}
