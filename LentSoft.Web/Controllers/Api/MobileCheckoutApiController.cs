using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LentSoft.Web.Data;
using LentSoft.Web.Services;

namespace LentSoft.Web.Controllers.Api;

[ApiController]
[Route("api/mobile/checkout")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MobileCheckoutApiController : ControllerBase
{
    private static readonly Regex ExpiryRegex = new(@"^(0[1-9]|1[0-2])\/[0-9]{2}$", RegexOptions.Compiled);
    private static readonly Regex CvvRegex = new(@"^[0-9]{3,4}$", RegexOptions.Compiled);

    private readonly ICartService _cartService;
    private readonly ICheckoutService _checkoutService;
    private readonly IPasarelaPagoService _pasarelaPagoService;
    private readonly LentSoftDbContext _context;
    private readonly ILogger<MobileCheckoutApiController>? _logger;

    public MobileCheckoutApiController(
        ICartService cartService,
        ICheckoutService checkoutService,
        IPasarelaPagoService pasarelaPagoService,
        LentSoftDbContext context,
        ILogger<MobileCheckoutApiController>? logger = null)
    {
        _cartService = cartService;
        _checkoutService = checkoutService;
        _pasarelaPagoService = pasarelaPagoService;
        _context = context;
        _logger = logger;
    }

    private int GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : 0;
    }

    [HttpPost]
    public async Task<IActionResult> Checkout([FromBody] MobileCheckoutRequest? request)
    {
        var userId = GetCurrentUserId();
        if (userId <= 0) return Unauthorized();

        if (request == null || request.Items == null || request.Items.Count == 0)
        {
            return BadRequest(new { message = "Tu carrito está vacío. Agrega productos antes de realizar el pago." });
        }

        if (request.Items.Any(i => i.ProductId <= 0 || i.Cantidad <= 0))
        {
            return BadRequest(new { message = "Todos los productos deben tener una cantidad mayor a cero." });
        }

        if (string.IsNullOrWhiteSpace(request.DireccionEnvio))
        {
            return BadRequest(new { message = "La dirección de envío es obligatoria." });
        }

        if (request.DireccionEnvio.Trim().Length > 500)
        {
            return BadRequest(new { message = "La dirección no puede exceder los 500 caracteres." });
        }

        if (string.IsNullOrWhiteSpace(request.NombreTarjeta) || request.NombreTarjeta.Trim().Length > 100)
        {
            return BadRequest(new { message = "El nombre en la tarjeta es obligatorio y no puede exceder los 100 caracteres." });
        }

        var numeroLimpio = LimpiarNumeroTarjeta(request.NumeroTarjeta);
        if (string.IsNullOrWhiteSpace(numeroLimpio) ||
            numeroLimpio.Length < 13 ||
            numeroLimpio.Length > 19 ||
            !numeroLimpio.All(char.IsDigit) ||
            !_pasarelaPagoService.ValidarAlgoritmoLuhn(numeroLimpio))
        {
            return BadRequest(new { message = "El número de tarjeta no es válido. Revisa que esté completo y escrito correctamente." });
        }

        if (string.IsNullOrWhiteSpace(request.Expiracion) || !ExpiryRegex.IsMatch(request.Expiracion.Trim()))
        {
            return BadRequest(new { message = "La fecha de expiración es obligatoria y debe tener formato MM/AA." });
        }

        if (EstaTarjetaVencida(request.Expiracion.Trim()))
        {
            return BadRequest(new { message = "La tarjeta está vencida. Usa una tarjeta con fecha vigente." });
        }

        var cvvTrimmed = request.Cvv?.Trim() ?? string.Empty;
        if (!CvvRegex.IsMatch(cvvTrimmed))
        {
            return BadRequest(new { message = "El código de seguridad (CVV) debe tener 3 o 4 dígitos." });
        }

        try
        {
            var groupedItems = request.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Cantidad = g.Sum(x => x.Cantidad) })
                .ToList();

            var productIds = groupedItems.Select(x => x.ProductId).ToList();
            var productsById = await _context.Products
                .AsNoTracking()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            // Pre-validación de stock en solo lectura antes de tocar el carrito o iniciar transacción
            foreach (var item in groupedItems)
            {
                productsById.TryGetValue(item.ProductId, out var product);
                if (product == null || !product.Activo || !product.HasStock(item.Cantidad))
                {
                    var nombre = product?.Nombre ?? $"Producto #{item.ProductId}";
                    var disponible = product != null && product.Activo ? product.Stock : 0;
                    return BadRequest(new
                    {
                        message = $"No hay stock suficiente de {nombre}. Disponible: {disponible}.",
                        failedProductId = item.ProductId,
                        nombre,
                        failedProductName = nombre
                    });
                }
            }

            // Cargar al carrito del servidor del usuario (limpiar primero)
            try
            {
                await _cartService.ClearCartAsync(userId);
                foreach (var item in groupedItems)
                {
                    await _cartService.AddToCartAsync(userId, item.ProductId, item.Cantidad);
                }
            }
            catch (InvalidOperationException ex)
            {
                await SafeClearCartAsync(userId);
                return BadRequest(new { message = ex.Message });
            }
            catch (ArgumentException)
            {
                await SafeClearCartAsync(userId);
                return BadRequest(new { message = "Uno o más productos seleccionados no están disponibles." });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error al cargar carrito móvil para usuario {UserId}", userId);
                await SafeClearCartAsync(userId);
                return StatusCode(500, new { message = "Ocurrió un error al preparar tu compra. Intenta nuevamente." });
            }

            var checkoutResult = await _checkoutService.ConfirmarCompraAsync(userId, new CheckoutConfirmRequest
            {
                NumeroTarjeta = request.NumeroTarjeta,
                NombreTarjeta = request.NombreTarjeta.Trim(),
                Expiracion = request.Expiracion.Trim(),
                Cvv = cvvTrimmed,
                DireccionEnvio = request.DireccionEnvio.Trim()
            });

            if (checkoutResult.Success && checkoutResult.Order != null)
            {
                var invoice = await _context.Invoices
                    .AsNoTracking()
                    .Where(i => i.OrderId == checkoutResult.Order.Id && i.Activo)
                    .Select(i => new { i.Id, i.NumeroFactura })
                    .FirstOrDefaultAsync();

                return Ok(new
                {
                    orderId = checkoutResult.Order.Id,
                    numeroPedido = $"ORD-{checkoutResult.Order.Id:D4}",
                    invoiceId = invoice?.Id ?? 0,
                    numeroFactura = invoice?.NumeroFactura ?? string.Empty,
                    total = Math.Round(checkoutResult.Order.Total, 2, MidpointRounding.AwayFromZero),
                    mensaje = checkoutResult.Message
                });
            }

            return checkoutResult.Status switch
            {
                CheckoutStatus.EmptyCart => BadRequest(new { message = checkoutResult.Message }),
                CheckoutStatus.OutOfStock => BadRequest(new
                {
                    message = checkoutResult.Message,
                    failedProductId = checkoutResult.FailedProductId,
                    nombre = checkoutResult.FailedProductName,
                    failedProductName = checkoutResult.FailedProductName
                }),
                CheckoutStatus.PaymentFailed => BadRequest(new { message = TraducirMensajePasarela(checkoutResult.Message) }),
                CheckoutStatus.DuplicateOrConflict => Conflict(new { message = checkoutResult.Message }),
                _ => StatusCode(500, new { message = "Ocurrió un error al procesar tu compra. Intenta nuevamente." })
            };
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error inesperado en MobileCheckoutApiController para usuario {UserId}", userId);
            return StatusCode(500, new { message = "Ocurrió un error al procesar tu compra. Intenta nuevamente." });
        }
    }

    private async Task SafeClearCartAsync(int userId)
    {
        try
        {
            await _cartService.ClearCartAsync(userId);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "No se pudo limpiar el carrito tras error de preparación para usuario {UserId}", userId);
        }
    }

    private static string LimpiarNumeroTarjeta(string? numeroTarjeta)
    {
        return numeroTarjeta?.Replace(" ", "").Replace("-", "").Trim() ?? string.Empty;
    }

    private static bool EstaTarjetaVencida(string fechaExpiracion)
    {
        var parts = fechaExpiracion.Split('/');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0].Trim(), out int mes) || mes < 1 || mes > 12) return false;
        if (!int.TryParse(parts[1].Trim(), out int anioShort) || anioShort < 0 || anioShort > 99) return false;

        int anio = 2000 + anioShort;
        var lastDayOfMonth = DateTime.DaysInMonth(anio, mes);
        var expDate = new DateTime(anio, mes, lastDayOfMonth, 23, 59, 59, DateTimeKind.Utc);
        return expDate < DateTime.UtcNow;
    }

    private static string TraducirMensajePasarela(string? mensaje)
    {
        if (string.IsNullOrWhiteSpace(mensaje))
        {
            return "No pudimos procesar el pago. Inténtalo nuevamente.";
        }

        if (mensaje.Contains("Luhn", StringComparison.OrdinalIgnoreCase))
        {
            return "No pudimos validar tu tarjeta. Revisa el número e inténtalo de nuevo.";
        }

        if (mensaje.Contains("vencida", StringComparison.OrdinalIgnoreCase))
        {
            return "Tu tarjeta está vencida. Usa otra tarjeta.";
        }

        if (mensaje.Contains("rechazada por el banco", StringComparison.OrdinalIgnoreCase))
        {
            return "Tu banco rechazó el pago. Intenta con otra tarjeta.";
        }

        if (mensaje.Contains("límite máximo", StringComparison.OrdinalIgnoreCase))
        {
            return "Demasiados intentos fallidos. Espera unos minutos e inténtalo de nuevo.";
        }

        return "No pudimos procesar el pago. Inténtalo nuevamente.";
    }
}

public class MobileCheckoutRequest
{
    public List<MobileCheckoutItemRequest> Items { get; set; } = new();
    public string NumeroTarjeta { get; set; } = string.Empty;
    public string NombreTarjeta { get; set; } = string.Empty;
    public string Expiracion { get; set; } = string.Empty;
    public string Cvv { get; set; } = string.Empty;
    public string DireccionEnvio { get; set; } = string.Empty;
}

public class MobileCheckoutItemRequest
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    public int Cantidad { get; set; }
}
