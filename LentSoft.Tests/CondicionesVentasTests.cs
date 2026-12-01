using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using LentSoft.Web.Controllers;
using LentSoft.Web.Data;
using LentSoft.Web.Models.DTOs;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Models.ViewModels;
using LentSoft.Web.Services;
using Xunit;

namespace LentSoft.Tests;

public class CondicionesVentasTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly LentSoftDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly InvoiceService _invoiceService;
    private readonly User _usuario;

    public CondicionesVentasTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<LentSoftDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new LentSoftDbContext(options);
        _context.Database.EnsureCreated();

        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Facturacion:ResolucionDianNumero"] = "18764028920000",
                ["Facturacion:RangoAutorizadoDesde"] = "FAC-2026-0001",
                ["Facturacion:RangoAutorizadoHasta"] = "FAC-2026-9999",
                ["Facturacion:NitEmisor"] = "9001234567"
            })
            .Build();

        _invoiceService = new InvoiceService(_context, _configuration);

        _usuario = new User
        {
            Nombre = "Comprador",
            Apellido = "Test",
            TipoDocumento = "CC",
            NumeroDocumento = "1122334455",
            Email = "comprador@lentsoft.test",
            PasswordHash = "hash123",
            Role = "usuario",
            Activo = true
        };
        _context.Users.Add(_usuario);
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ─────────────────────────────────────────────────────────────
    // 1. ATOMICIDAD DEL CHECKOUT
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Atomicidad_FalloEnSegundoProducto_RevierteTransaccionCompleta()
    {
        var prod1 = new Product { Nombre = "Lente A", Precio = 50000m, PorcentajeIva = 19m, Stock = 10, StockBodega = 10, Activo = true };
        var prod2 = new Product { Nombre = "Lente B", Precio = 80000m, PorcentajeIva = 19m, Stock = 5, StockBodega = 5, Activo = true };
        _context.Products.AddRange(prod1, prod2);
        await _context.SaveChangesAsync();

        var cart = new Cart
        {
            Id = 1,
            UserId = _usuario.Id,
            CartItems = new List<CartItem>
            {
                new CartItem { ProductId = prod1.Id, Product = prod1, Cantidad = 2, PrecioUnitario = 50000m },
                new CartItem { ProductId = prod2.Id, Product = prod2, Cantidad = 1, PrecioUnitario = 80000m }
            }
        };

        var realInventoryService = new InventoryService(
            _context,
            Options.Create(new InventorySettings { LowStockThreshold = 2, MaxStock = 1000 }),
            new HttpContextAccessor());

        // Decorador que lanza excepción al disminuir stock del segundo producto
        var throwingInventory = new DecoratorInventoryService(realInventoryService, prod2.Id);

        var controller = CrearCheckoutController(cart, throwingInventory);

        var initialOrders = await _context.Orders.CountAsync();
        var initialOrderItems = await _context.OrderItems.CountAsync();
        var initialInvoices = await _context.Invoices.CountAsync();
        var initialMovements = await _context.InventoryMovements.CountAsync();
        var initialPagos = await _context.PagosVentas.CountAsync();
        var initialAprobadas = await _context.TransaccionesPagos.CountAsync(t => t.Estado == "aprobado");

        var model = new CheckoutViewModel
        {
            NumeroTarjeta = "4111 1111 1111 1111",
            NombreTarjeta = "Comprador Test",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Cra 15 #85-10"
        };

        var result = await controller.ConfirmarPago(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("Index", viewResult.ViewName);
        Assert.True(controller.ModelState.ErrorCount > 0);

        // Verificaciones de atomicidad: 0 registros nuevos
        Assert.Equal(initialOrders, await _context.Orders.CountAsync());
        Assert.Equal(initialOrderItems, await _context.OrderItems.CountAsync());
        Assert.Equal(initialInvoices, await _context.Invoices.CountAsync());
        Assert.Equal(initialPagos, await _context.PagosVentas.CountAsync());
        Assert.Equal(initialAprobadas, await _context.TransaccionesPagos.CountAsync(t => t.Estado == "aprobado"));
        Assert.Equal(initialMovements, await _context.InventoryMovements.CountAsync());

        // El stock del primer producto no debe haber cambiado
        var prod1Db = await _context.Products.FindAsync(prod1.Id);
        Assert.NotNull(prod1Db);
        Assert.Equal(10, prod1Db!.Stock);

        var prod2Db = await _context.Products.FindAsync(prod2.Id);
        Assert.NotNull(prod2Db);
        Assert.Equal(5, prod2Db!.Stock);
    }

    [Fact]
    public async Task Atomicidad_SegundoProductoSinStock_RechazaYNoCreaNada()
    {
        var prod1 = new Product { Nombre = "Lente A", Precio = 50000m, PorcentajeIva = 19m, Stock = 10, StockBodega = 10, Activo = true };
        var prod2 = new Product { Nombre = "Lente B Sin Stock", Precio = 80000m, PorcentajeIva = 19m, Stock = 0, StockBodega = 0, Activo = true };
        _context.Products.AddRange(prod1, prod2);
        await _context.SaveChangesAsync();

        var cart = new Cart
        {
            Id = 2,
            UserId = _usuario.Id,
            CartItems = new List<CartItem>
            {
                new CartItem { ProductId = prod1.Id, Product = prod1, Cantidad = 1, PrecioUnitario = 50000m },
                new CartItem { ProductId = prod2.Id, Product = prod2, Cantidad = 1, PrecioUnitario = 80000m }
            }
        };

        var realInventoryService = new InventoryService(
            _context,
            Options.Create(new InventorySettings { LowStockThreshold = 2, MaxStock = 1000 }),
            new HttpContextAccessor());

        var controller = CrearCheckoutController(cart, realInventoryService);

        var initialOrders = await _context.Orders.CountAsync();
        var initialInvoices = await _context.Invoices.CountAsync();
        var initialMovements = await _context.InventoryMovements.CountAsync();

        var model = new CheckoutViewModel
        {
            NumeroTarjeta = "4111 1111 1111 1111",
            NombreTarjeta = "Comprador Test",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Cra 15 #85-10"
        };

        var result = await controller.ConfirmarPago(model);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("Index", viewResult.ViewName);
        Assert.True(controller.ModelState.ErrorCount > 0);

        Assert.Equal(initialOrders, await _context.Orders.CountAsync());
        Assert.Equal(initialInvoices, await _context.Invoices.CountAsync());
        Assert.Equal(initialMovements, await _context.InventoryMovements.CountAsync());

        var prod1Db = await _context.Products.FindAsync(prod1.Id);
        Assert.Equal(10, prod1Db!.Stock);
    }

    // ─────────────────────────────────────────────────────────────
    // 2. RESTRICCIÓN DE ROLES POR REFLEXIÓN
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void Roles_AccionesModificacionInventario_RequierenRolAdmin()
    {
        var controllerType = typeof(VentasController);

        var classAuthorize = controllerType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(classAuthorize);
        Assert.Equal("ventas,admin", classAuthorize!.Roles);

        var accionesAdmin = new[]
        {
            "CreateProduct",
            "EditProduct",
            "DeleteProductImage",
            "DeleteProduct",
            "ToggleProductStatus",
            "BulkToggleStatus",
            "CreateMovement"
        };

        foreach (var actionName in accionesAdmin)
        {
            var method = controllerType.GetMethod(actionName);
            Assert.True(method != null, $"El método '{actionName}' debe existir en VentasController.");
            var authAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.True(authAttr != null, $"El método '{actionName}' debe tener [Authorize].");
            Assert.Equal("admin", authAttr!.Roles);
        }

        // RegistrarVenta NO debe tener restricción solo-admin
        var registrarVentaMethod = controllerType.GetMethod("RegistrarVenta");
        Assert.NotNull(registrarVentaMethod);
        var registrarVentaAuth = registrarVentaMethod!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.True(registrarVentaAuth == null || registrarVentaAuth.Roles != "admin");
    }

    // ─────────────────────────────────────────────────────────────
    // 3. DECIMALES Y TOTALES EXACTOS
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Decimales_Producto33333_33Por3_CalculosExactos()
    {
        var product = new Product
        {
            Nombre = "Montura Especial",
            Precio = 33333.33m,
            PorcentajeIva = 19m,
            Stock = 10,
            Activo = true
        };
        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        var desglose = FacturaCalculo.DesglosarLinea(product.Precio, 3, product.PorcentajeIva);
        Assert.Equal(99999.99m, desglose.TotalLinea);
        Assert.Equal(desglose.TotalLinea, desglose.BaseLinea + desglose.IvaLinea);

        var order = new Order
        {
            UserId = _usuario.Id,
            Total = 99999.99m,
            MontoPagado = 99999.99m,
            Estado = "pagado",
            EstadoPago = "pagado",
            Activo = true,
            FechaPedido = DateTime.UtcNow,
            OrderItems = new List<OrderItem>
            {
                new OrderItem
                {
                    ProductId = product.Id,
                    Product = product,
                    Cantidad = 3,
                    PrecioUnitario = 33333.33m
                }
            }
        };
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        var invoice = await _invoiceService.CreateAsync(new Invoice { OrderId = order.Id });

        Assert.Equal(99999.99m, order.Total);
        Assert.Equal(99999.99m, invoice.Total);
        Assert.Equal(invoice.Total, invoice.Subtotal + invoice.Impuestos);
        Assert.Equal("COP $99.999,99", FacturaCalculo.FormatearCop(99999.99m));
    }

    // ─────────────────────────────────────────────────────────────
    // 4. PRUEBA DE PROPIEDAD: 200 COMBINACIONES ALEATORIAS
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Propiedad_200CombinacionesAleatorias_SubtotalMasImpuestosIgualTotal()
    {
        var rnd = new Random(42);
        decimal[] rates = [0m, 5m, 19m];

        for (int i = 0; i < 200; i++)
        {
            int lineCount = rnd.Next(1, 6);
            var orderItems = new List<OrderItem>();
            decimal orderTotal = 0m;

            for (int l = 0; l < lineCount; l++)
            {
                var price = Math.Round((decimal)(rnd.NextDouble() * 500000 + 10), 2, MidpointRounding.AwayFromZero);
                var qty = rnd.Next(1, 10);
                var rate = rates[rnd.Next(rates.Length)];

                var p = new Product
                {
                    Nombre = $"Prod-{i}-{l}",
                    Precio = price,
                    PorcentajeIva = rate,
                    Stock = 100,
                    Activo = true
                };
                _context.Products.Add(p);
                await _context.SaveChangesAsync();

                var lineDesglose = FacturaCalculo.DesglosarLinea(price, qty, rate);
                Assert.Equal(lineDesglose.TotalLinea, lineDesglose.BaseLinea + lineDesglose.IvaLinea);

                orderTotal += lineDesglose.TotalLinea;
                orderItems.Add(new OrderItem
                {
                    ProductId = p.Id,
                    Product = p,
                    Cantidad = qty,
                    PrecioUnitario = price
                });
            }

            var order = new Order
            {
                UserId = _usuario.Id,
                Total = orderTotal,
                MontoPagado = orderTotal,
                Estado = "pagado",
                EstadoPago = "pagado",
                Activo = true,
                FechaPedido = DateTime.UtcNow,
                OrderItems = orderItems
            };
            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            var invoice = await _invoiceService.CreateAsync(new Invoice { OrderId = order.Id });

            Assert.Equal(order.Total, invoice.Total);
            Assert.Equal(invoice.Total, invoice.Subtotal + invoice.Impuestos);
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 5. TICKET PROMEDIO: SOLO PEDIDOS DEL MISMO MES
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task TicketPromedio_CalculaConPedidosDelMismoMesExcluyendoMesesAnteriores()
    {
        var now = DateTime.UtcNow;
        var inicioMes = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        // Pedido del mes anterior (debe excluirse del ticket promedio del mes)
        var orderMesAnterior = new Order
        {
            UserId = _usuario.Id,
            Total = 100000m,
            MontoPagado = 100000m,
            Estado = "pagado",
            EstadoPago = "pagado",
            Activo = true,
            FechaPedido = inicioMes.AddDays(-5)
        };

        // Pedidos del mes actual
        var orderMesActual1 = new Order
        {
            UserId = _usuario.Id,
            Total = 200000m,
            MontoPagado = 200000m,
            Estado = "pagado",
            EstadoPago = "pagado",
            Activo = true,
            FechaPedido = inicioMes.AddDays(2)
        };
        var orderMesActual2 = new Order
        {
            UserId = _usuario.Id,
            Total = 400000m,
            MontoPagado = 400000m,
            Estado = "pagado",
            EstadoPago = "pagado",
            Activo = true,
            FechaPedido = inicioMes.AddDays(3)
        };

        _context.Orders.AddRange(orderMesAnterior, orderMesActual1, orderMesActual2);
        await _context.SaveChangesAsync();

        var emailService = new StubEmailService();
        var tokenService = new StubSaleConfirmationTokenService();
        var ventasService = new VentasService(
            _context,
            _invoiceService,
            tokenService,
            emailService,
            NullLogger<VentasService>.Instance);

        var dashboard = await ventasService.ObtenerDashboardAsync(
            section: "general",
            subtab: "productos",
            searchTerm: null,
            page: 1,
            pageSize: 10,
            currentUserId: _usuario.Id);

        // Ventas del mes: 200.000 + 400.000 = 600.000
        // Pedidos del mes: 2
        // Ticket promedio: 600.000 / 2 = 300.000
        Assert.Equal(600000m, dashboard.VentasDelMes);
        Assert.Equal(300000m, dashboard.TicketPromedio);
    }

    // ─────────────────────────────────────────────────────────────
    // HELPERS & STUBS
    // ─────────────────────────────────────────────────────────────

    private CheckoutController CrearCheckoutController(Cart cart, IInventoryService inventoryService)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, _usuario.Id.ToString()),
                new Claim(ClaimTypes.Role, "usuario")
            }, "TestAuth"))
        };

        return new CheckoutController(
            new StubCartService(cart),
            _context,
            new StubPasarelaPagoService(_context),
            inventoryService,
            _invoiceService,
            NullLogger<CheckoutController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new StubTempDataProvider())
        };
    }

    private sealed class DecoratorInventoryService : IInventoryService
    {
        private readonly IInventoryService _inner;
        private readonly int _failOnProductId;

        public DecoratorInventoryService(IInventoryService inner, int failOnProductId)
        {
            _inner = inner;
            _failOnProductId = failOnProductId;
        }

        public int MaxStock => _inner.MaxStock;
        public int LowStockThreshold => _inner.LowStockThreshold;

        public async Task<Product> DisminuirStockAsync(int productId, int cantidad, string motivo, string? responsable = null, string? nota = null, string? referencia = null, string? ubicacion = null)
        {
            if (productId == _failOnProductId)
            {
                throw new InvalidOperationException("Fallo simulado al disminuir stock del segundo producto");
            }
            return await _inner.DisminuirStockAsync(productId, cantidad, motivo, responsable, nota, referencia, ubicacion);
        }

        public Task<Product> AumentarStockAsync(int productId, int cantidad, string motivo, string? responsable = null, string? nota = null, string? referencia = null, string? ubicacion = null) =>
            _inner.AumentarStockAsync(productId, cantidad, motivo, responsable, nota, referencia, ubicacion);

        public Task<SupplierOrder> ProcesarRecepcionPedidoProveedorAsync(int supplierOrderId, string? responsable = null) =>
            _inner.ProcesarRecepcionPedidoProveedorAsync(supplierOrderId, responsable);

        public Task<SupplierOrder> ProcesarRecepcionParcialPedidoProveedorAsync(int supplierOrderId, int cantidadRecibida, string? responsable = null) =>
            _inner.ProcesarRecepcionParcialPedidoProveedorAsync(supplierOrderId, cantidadRecibida, responsable);

        public Task<SalesOrder> ProcesarPedidoVentaAsync(SalesOrder order, int? productId = null, string? sku = null, string? responsable = null) =>
            _inner.ProcesarPedidoVentaAsync(order, productId, sku, responsable);

        public Task RegistrarMovimientoAsync(int productId, string tipo, int cantidad, string? responsable = null, string? motivo = null, string? nota = null, string? referencia = null) =>
            _inner.RegistrarMovimientoAsync(productId, tipo, cantidad, responsable, motivo, nota, referencia);
    }

    private sealed class StubCartService : ICartService
    {
        private readonly Cart _cart;
        public StubCartService(Cart cart) => _cart = cart;
        public Task<CartItem> AddToCartAsync(int userId, int productId, int cantidad) => throw new NotImplementedException();
        public Task<Cart?> GetCartAsync(int userId) => Task.FromResult<Cart?>(_cart);
        public Task<CartItem?> UpdateQuantityAsync(int userId, int productId, int cantidad) => throw new NotImplementedException();
        public Task<bool> RemoveItemAsync(int userId, int productId) => throw new NotImplementedException();
        public Task<bool> ClearCartAsync(int userId) => Task.FromResult(true);
    }

    private sealed class StubPasarelaPagoService : IPasarelaPagoService
    {
        private readonly LentSoftDbContext _context;

        public StubPasarelaPagoService(LentSoftDbContext context)
        {
            _context = context;
        }

        public async Task<ResultadoTransaccionDTO> ProcesarPagoTarjetaAsync(TarjetaPagoDTO dto)
        {
            var tx = new TransaccionPago
            {
                Monto = dto.Monto,
                Estado = "aprobado",
                CodigoAutorizacion = "AUTH-TEST",
                MensajeRespuesta = "Aprobado",
                UltimosDigitosTarjeta = "1111",
                MarcaTarjeta = "Visa",
                Fecha = DateTime.UtcNow
            };
            _context.TransaccionesPagos.Add(tx);
            await _context.SaveChangesAsync();

            return new ResultadoTransaccionDTO
            {
                Exitoso = true,
                Mensaje = "Aprobado",
                Transaccion = tx
            };
        }

        public bool ValidarAlgoritmoLuhn(string numeroTarjeta) => true;
        public string DetectarMarcaTarjeta(string numeroTarjeta) => "Visa";
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed class StubEmailService : IEmailService
    {
        public Task SendPasswordResetEmailAsync(string toEmail, string resetLink) => Task.CompletedTask;
        public Task SendSaleConfirmationEmailAsync(string toEmail, Order order, string confirmLink) => Task.CompletedTask;
    }

    private sealed class StubSaleConfirmationTokenService : ISaleConfirmationTokenService
    {
        public string GenerateToken(int saleId) => "token-123";
        public int? ValidateToken(string token) => 1;
    }
}
