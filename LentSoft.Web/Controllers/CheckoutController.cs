using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Models.ViewModels;
using LentSoft.Web.Services;

namespace LentSoft.Web.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly ICartService _cartService;
    private readonly LentSoftDbContext _context;
    private readonly IPasarelaPagoService _pasarelaPagoService;
    private readonly ICheckoutService _checkoutService;
    private readonly ILogger<CheckoutController>? _logger;

    [ActivatorUtilitiesConstructor]
    public CheckoutController(
        ICartService cartService,
        LentSoftDbContext context,
        IPasarelaPagoService pasarelaPagoService,
        ICheckoutService checkoutService,
        ILogger<CheckoutController>? logger = null)
    {
        _cartService = cartService;
        _context = context;
        _pasarelaPagoService = pasarelaPagoService;
        _checkoutService = checkoutService;
        _logger = logger;
    }

    public CheckoutController(
        ICartService cartService,
        LentSoftDbContext context,
        IPasarelaPagoService pasarelaPagoService,
        IInventoryService _,
        IInvoiceService? invoiceService = null,
        ILogger<CheckoutController>? logger = null)
        : this(cartService, context, pasarelaPagoService, new CheckoutService(context, pasarelaPagoService, invoiceService), logger)
    {
    }

    private int GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdStr, out var userId) ? userId : 0;
    }

    public async Task<IActionResult> Index()
    {
        var userId = GetCurrentUserId();
        var cart = await _cartService.GetCartAsync(userId);
        if (cart == null || !cart.CartItems.Any())
        {
            TempData["ErrorMessage"] = "Tu carrito está vacío. Agrega productos antes de realizar el pago.";
            return RedirectToAction("Index", "Cart");
        }

        var viewModel = new CheckoutViewModel
        {
            Cart = cart
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmarPago(CheckoutViewModel model)
    {
        var userId = GetCurrentUserId();
        var cart = await _cartService.GetCartAsync(userId);

        if (cart == null || !cart.CartItems.Any())
        {
            TempData["ErrorMessage"] = "Tu carrito está vacío.";
            return RedirectToAction("Index", "Cart");
        }

        if (!string.IsNullOrWhiteSpace(model.NumeroTarjeta))
        {
            var numeroLimpio = LimpiarNumeroTarjeta(model.NumeroTarjeta);
            if (numeroLimpio.Length < 13 || numeroLimpio.Length > 19 || !numeroLimpio.All(char.IsDigit) || !_pasarelaPagoService.ValidarAlgoritmoLuhn(numeroLimpio))
            {
                ModelState.AddModelError(nameof(model.NumeroTarjeta), "El número de tarjeta no es válido. Revisa que esté completo y escrito correctamente.");
            }
        }

        if (!string.IsNullOrWhiteSpace(model.Expiracion) && EstaTarjetaVencida(model.Expiracion))
        {
            ModelState.AddModelError(nameof(model.Expiracion), "La tarjeta está vencida. Usa una tarjeta con fecha vigente.");
        }

        if (!ModelState.IsValid)
        {
            model.Cart = cart;
            return View("Index", model);
        }

        // Pre-validación rápida antes de intentar la transacción atómica
        foreach (var item in cart.CartItems)
        {
            if (item.Product == null || !item.Product.HasStock(item.Cantidad))
            {
                var nombre = item.Product?.Nombre ?? $"Producto #{item.ProductId}";
                var disponible = item.Product?.Stock ?? 0;
                ModelState.AddModelError("", $"No hay stock suficiente de {nombre}. Disponible: {disponible}.");
            }
        }

        if (!ModelState.IsValid)
        {
            model.Cart = cart;
            return View("Index", model);
        }

        var result = await _checkoutService.ConfirmarCompraAsync(userId, new CheckoutConfirmRequest
        {
            NumeroTarjeta = model.NumeroTarjeta,
            NombreTarjeta = model.NombreTarjeta,
            Expiracion = model.Expiracion,
            Cvv = model.Cvv,
            DireccionEnvio = model.DireccionEnvio
        }, cart);

        if (result.Success && result.Order != null)
        {
            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction("Confirmacion", new { orderId = result.Order.Id });
        }

        if (result.Status == CheckoutStatus.EmptyCart || result.Status == CheckoutStatus.DuplicateOrConflict)
        {
            TempData["ErrorMessage"] = result.Message;
            return RedirectToAction("Index", "Cart");
        }

        if (result.Status == CheckoutStatus.PaymentFailed)
        {
            ModelState.AddModelError("", TraducirMensajePasarela(result.Message));
            model.Cart = await _cartService.GetCartAsync(userId) ?? cart;
            return View("Index", model);
        }

        // Falta de stock u otro error controlado: recargar el carrito actualizado (con el agotado ya ajustado/quitado)
        var updatedCart = await _cartService.GetCartAsync(userId);
        TempData["ErrorMessage"] = result.Message;
        ModelState.AddModelError("", result.Message);
        model.Cart = updatedCart ?? cart;
        return View("Index", model);
    }

    public async Task<IActionResult> Confirmacion(int orderId)
    {
        var userId = GetCurrentUserId();
        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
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
