using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;

namespace LentSoft.Web.Services;

/// <summary>
/// Servicio transaccional y atómico para confirmación de compras desde el carrito.
/// Previene condiciones de carrera, stock negativo, deadlocks y órdenes duplicadas.
/// </summary>
public class CheckoutService : ICheckoutService
{
    private readonly LentSoftDbContext _context;
    private readonly IPasarelaPagoService _pasarelaPagoService;
    private readonly IInvoiceService? _invoiceService;
    private readonly ILogger<CheckoutService>? _logger;

    private const int MaxTransientRetries = 2;

    public CheckoutService(
        LentSoftDbContext context,
        IPasarelaPagoService pasarelaPagoService,
        IInvoiceService? invoiceService = null,
        ILogger<CheckoutService>? logger = null)
    {
        _context = context;
        _pasarelaPagoService = pasarelaPagoService;
        _invoiceService = invoiceService;
        _logger = logger;
    }

    public CheckoutService(
        LentSoftDbContext context,
        IPasarelaPagoService pasarelaPagoService,
        ILogger<CheckoutService>? logger)
        : this(context, pasarelaPagoService, null, logger)
    {
    }

    public async Task<CheckoutConfirmResult> ConfirmarCompraAsync(int userId, CheckoutConfirmRequest request, Cart? fallbackCart = null)
    {
        for (int attempt = 0; attempt <= MaxTransientRetries; attempt++)
        {
            try
            {
                return await ExecuteConfirmOnceAsync(userId, request, fallbackCart);
            }
            catch (SqlException ex) when ((ex.Number == 1205 || ex.Number == -2) && attempt < MaxTransientRetries)
            {
                _logger?.LogWarning(ex, "Error transitorio SQL ({SqlNumber}) en checkout de usuario {UserId}. Reintento {Attempt}/{MaxRetries}.",
                    ex.Number, userId, attempt + 1, MaxTransientRetries);
                await Task.Delay(35 * (attempt + 1));
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx && (sqlEx.Number == 1205 || sqlEx.Number == -2) && attempt < MaxTransientRetries)
            {
                _logger?.LogWarning(ex, "Deadlock/timeout en checkout de usuario {UserId}. Reintento {Attempt}/{MaxRetries}.",
                    userId, attempt + 1, MaxTransientRetries);
                await Task.Delay(35 * (attempt + 1));
            }
        }

        return new CheckoutConfirmResult
        {
            Status = CheckoutStatus.Error,
            Message = "El sistema está experimentando alta concurrencia. Por favor intenta confirmar tu compra nuevamente."
        };
    }

    private async Task<CheckoutConfirmResult> ExecuteConfirmOnceAsync(int userId, CheckoutConfirmRequest request, Cart? fallbackCart = null)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var cart = await _context.Carts
                .Include(c => c.CartItems)
                    .ThenInclude(ci => ci.Product)
                .FirstOrDefaultAsync(c => c.UserId == userId);

            var usingTransientCart = false;
            if (cart == null && fallbackCart != null && fallbackCart.CartItems.Any())
            {
                cart = fallbackCart;
                usingTransientCart = true;
            }

            if (cart == null || !cart.CartItems.Any())
            {
                await transaction.RollbackAsync();
                return new CheckoutConfirmResult
                {
                    Status = CheckoutStatus.EmptyCart,
                    Message = "Tu carrito está vacío o tu compra ya fue procesada."
                };
            }

            // Ordenar por ProductId ascendente para prevenir deadlocks cuando dos usuarios compran los mismos productos
            var orderedItems = cart.CartItems
                .OrderBy(ci => ci.ProductId)
                .ToList();

            var total = orderedItems.Sum(ci => ci.Subtotal);

            // 1. Descuento atómico condicional en BD por cada producto (nunca lee stock en C# para decidir)
            foreach (var item in orderedItems)
            {
                var affected = await _context.Products
                    .Where(p => p.Id == item.ProductId && p.Stock >= item.Cantidad)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(p => p.Stock, p => p.Stock - item.Cantidad)
                        .SetProperty(p => p.StockLocal, p => p.StockLocal >= item.Cantidad ? p.StockLocal - item.Cantidad : 0)
                        .SetProperty(p => p.StockBodega, p => p.StockLocal >= item.Cantidad ? p.StockBodega : (p.Stock - item.Cantidad))
                        .SetProperty(p => p.Activo, p => (p.Stock - item.Cantidad) > 0));

                if (affected == 0)
                {
                    await transaction.RollbackAsync();

                    var prodInfo = await _context.Products.AsNoTracking()
                        .Where(p => p.Id == item.ProductId)
                        .Select(p => new { p.Nombre, p.Stock })
                        .FirstOrDefaultAsync();

                    var prodNombre = prodInfo?.Nombre ?? item.Product?.Nombre ?? $"Producto #{item.ProductId}";
                    var currentStock = prodInfo?.Stock ?? 0;

                    // Quitar del carrito el ítem agotado (o ajustar si queda algo) conservando los demás ítems disponibles
                    await AdjustOrRemoveOutOfStockItemAsync(cart.Id, item.ProductId, currentStock);

                    return new CheckoutConfirmResult
                    {
                        Status = CheckoutStatus.OutOfStock,
                        FailedProductId = item.ProductId,
                        FailedProductName = prodNombre,
                        Message = currentStock <= 0
                            ? $"Lo sentimos, «{prodNombre}» ya no tiene stock disponible."
                            : $"Lo sentimos, «{prodNombre}» solo tiene {currentStock} unidad(es) disponible(s). Ajustamos tu carrito."
                    };
                }
            }

            // 2. Procesar pago simulado (si falla, el rollback revierte el descuento de stock)
            var numeroLimpio = LimpiarNumeroTarjeta(request.NumeroTarjeta);
            var dto = new TarjetaPagoDTO
            {
                NumeroTarjeta = request.NumeroTarjeta ?? string.Empty,
                NombreTitular = request.NombreTarjeta ?? string.Empty,
                FechaExpiracion = request.Expiracion ?? string.Empty,
                Cvv = request.Cvv ?? string.Empty,
                Monto = total,
                Responsable = $"Cliente #{userId} (Checkout Web)"
            };

            var resultadoPasarela = await _pasarelaPagoService.ProcesarPagoTarjetaAsync(dto);
            if (!resultadoPasarela.Exitoso)
            {
                await transaction.RollbackAsync();
                return new CheckoutConfirmResult
                {
                    Status = CheckoutStatus.PaymentFailed,
                    Message = resultadoPasarela.Mensaje
                };
            }

            // 3. Vaciar el carrito dentro de la misma transacción (protección atómica contra doble clic / reenvío)
            if (!usingTransientCart)
            {
                var deletedCartItems = await _context.CartItems
                    .Where(ci => ci.CartId == cart.Id)
                    .ExecuteDeleteAsync();

                if (deletedCartItems == 0)
                {
                    await transaction.RollbackAsync();
                    return new CheckoutConfirmResult
                    {
                        Status = CheckoutStatus.DuplicateOrConflict,
                        Message = "Esta compra ya fue procesada anteriormente."
                    };
                }
            }

            // 4. Crear orden, ítems, movimientos de inventario y pago
            var marca = _pasarelaPagoService.DetectarMarcaTarjeta(numeroLimpio);
            var ultimos4 = numeroLimpio.Length >= 4 ? numeroLimpio[^4..] : numeroLimpio;

            var order = new Order
            {
                UserId = userId,
                FechaPedido = DateTime.UtcNow,
                Estado = "pagado",
                EstadoPago = "pagado",
                DireccionEnvio = request.DireccionEnvio,
                Total = total,
                MontoPagado = total,
                MetodoPagoSimulado = $"Tarjeta {marca} (****{ultimos4})"
            };

            foreach (var item in orderedItems)
            {
                var updatedProduct = await _context.Products.AsNoTracking()
                    .Where(p => p.Id == item.ProductId)
                    .Select(p => new { p.Stock, p.Nombre })
                    .FirstOrDefaultAsync();

                var stockNuevo = updatedProduct?.Stock ?? 0;

                order.OrderItems.Add(new OrderItem
                {
                    ProductId = item.ProductId,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario
                });

                _context.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = item.ProductId,
                    NombreProducto = updatedProduct?.Nombre ?? item.Product?.Nombre,
                    Tipo = InventoryConstants.MovementTypes.Salida,
                    Motivo = InventoryConstants.MovementMotives.Venta,
                    Cantidad = item.Cantidad,
                    StockResultante = stockNuevo,
                    Fecha = DateTime.UtcNow,
                    Responsable = "Venta Online (Cliente)",
                    Referencia = "Venta Web",
                    Nota = "Venta checkout online",
                    Ubicacion = InventoryConstants.Ubicaciones.Local
                });
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            if (resultadoPasarela.Transaccion != null)
            {
                resultadoPasarela.Transaccion.VentaId = order.Id;
                _context.TransaccionesPagos.Update(resultadoPasarela.Transaccion);
            }

            var pago = new PagoVenta
            {
                VentaId = order.Id,
                Monto = total,
                FechaPago = DateTime.UtcNow,
                MetodoPago = $"Tarjeta {marca} (****{ultimos4})",
                Responsable = "Cliente (Pasarela Web)",
                NumeroComprobante = $"REC-{DateTime.UtcNow.Year}-{order.Id:D6}"
            };
            _context.PagosVentas.Add(pago);

            await _context.SaveChangesAsync();

            if (_invoiceService != null)
            {
                await _invoiceService.CreateAsync(new Invoice { OrderId = order.Id });
            }

            await transaction.CommitAsync();

            return new CheckoutConfirmResult
            {
                Status = CheckoutStatus.Success,
                Message = $"¡Pago procesado exitosamente por pasarela! {resultadoPasarela.Mensaje}",
                Order = order
            };
        }
        catch (SqlException)
        {
            await transaction.RollbackAsync();
            throw;
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            throw;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger?.LogError(ex, "Error inesperado en CheckoutService para usuario {UserId}", userId);
            return new CheckoutConfirmResult
            {
                Status = CheckoutStatus.Error,
                Message = "Ocurrió un error al procesar tu compra. Intenta nuevamente."
            };
        }
    }

    private async Task AdjustOrRemoveOutOfStockItemAsync(int cartId, int productId, int availableStock)
    {
        try
        {
            if (availableStock <= 0)
            {
                await _context.CartItems
                    .Where(ci => ci.CartId == cartId && ci.ProductId == productId)
                    .ExecuteDeleteAsync();
            }
            else
            {
                await _context.CartItems
                    .Where(ci => ci.CartId == cartId && ci.ProductId == productId)
                    .ExecuteUpdateAsync(s => s.SetProperty(ci => ci.Cantidad, availableStock));
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "No se pudo actualizar/quitar ítem {ProductId} del carrito {CartId}", productId, cartId);
        }
    }

    private static string LimpiarNumeroTarjeta(string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero)) return string.Empty;
        return new string(numero.Where(char.IsDigit).ToArray());
    }
}
