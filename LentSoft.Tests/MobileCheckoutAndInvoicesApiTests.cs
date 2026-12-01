using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using LentSoft.Web.Controllers.Api;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Services;
using Xunit;

namespace LentSoft.Tests;

public class MobileCheckoutAndInvoicesApiTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly LentSoftDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _memoryCache;
    private readonly CartService _cartService;
    private readonly InvoiceService _invoiceService;
    private readonly PagoVentaService _pagoVentaService;
    private readonly PasarelaPagoService _pasarelaPagoService;
    private readonly CheckoutService _checkoutService;
    private readonly PdfInvoiceService _pdfInvoiceService;
    private readonly User _usuarioA;
    private readonly User _usuarioB;

    public MobileCheckoutAndInvoicesApiTests()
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

        _memoryCache = new MemoryCache(new MemoryCacheOptions());
        _cartService = new CartService(_context);
        _invoiceService = new InvoiceService(_context, _configuration);
        _pagoVentaService = new PagoVentaService(_context);
        _pasarelaPagoService = new PasarelaPagoService(_context, _pagoVentaService, _memoryCache);
        _checkoutService = new CheckoutService(_context, _pasarelaPagoService, _invoiceService);
        _pdfInvoiceService = new PdfInvoiceService(_configuration);

        _usuarioA = new User
        {
            Nombre = "Camilo",
            Apellido = "Suarez",
            TipoDocumento = "CC",
            NumeroDocumento = "1012345678",
            Email = "camilo.mobile@lentsoft.test",
            PasswordHash = "hashA",
            Role = "usuario",
            Activo = true
        };

        _usuarioB = new User
        {
            Nombre = "Ana",
            Apellido = "Torres",
            TipoDocumento = "CC",
            NumeroDocumento = "1098765432",
            Email = "ana.mobile@lentsoft.test",
            PasswordHash = "hashB",
            Role = "usuario",
            Activo = true
        };

        _context.Users.AddRange(_usuarioA, _usuarioB);
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _memoryCache.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private MobileCheckoutApiController CrearCheckoutController(int userId)
    {
        return new MobileCheckoutApiController(
            _cartService,
            _checkoutService,
            _pasarelaPagoService,
            _context,
            NullLogger<MobileCheckoutApiController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(ClaimTypes.Role, "usuario")
                    }, "JwtTest"))
                }
            }
        };
    }

    private MobileInvoicesApiController CrearInvoicesController(int userId)
    {
        return new MobileInvoicesApiController(
            _context,
            _pdfInvoiceService,
            _configuration)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        new Claim(ClaimTypes.Role, "usuario")
                    }, "JwtTest"))
                }
            }
        };
    }

    private async Task<Product> CrearProductoAsync(string nombre, decimal precio, int stock)
    {
        var product = new Product
        {
            Nombre = nombre,
            Categoria = "monturas",
            Precio = precio,
            PorcentajeIva = 19m,
            StockBodega = stock,
            StockLocal = 0,
            Stock = stock,
            Activo = true
        };
        _context.Products.Add(product);
        await _context.SaveChangesAsync();
        return product;
    }

    [Fact]
    public async Task Checkout_Feliz_CreaOrderYInvoiceYDescuentaStock()
    {
        var product = await CrearProductoAsync("Montura Titanium Mobile", 300000m, 10);
        var controller = CrearCheckoutController(_usuarioA.Id);

        var request = new MobileCheckoutRequest
        {
            Items = new List<MobileCheckoutItemRequest>
            {
                new() { ProductId = product.Id, Cantidad = 2 }
            },
            NumeroTarjeta = "4111 1111 1111 1111",
            NombreTarjeta = "Camilo Suarez",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Calle 45 # 12-34, Bogotá"
        };

        var actionResult = await controller.Checkout(request);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
        var root = json.RootElement;

        var orderId = root.GetProperty("orderId").GetInt32();
        var invoiceId = root.GetProperty("invoiceId").GetInt32();
        var numeroFactura = root.GetProperty("numeroFactura").GetString();
        var total = root.GetProperty("total").GetDecimal();

        Assert.True(orderId > 0);
        Assert.True(invoiceId > 0);
        Assert.False(string.IsNullOrWhiteSpace(numeroFactura));
        Assert.Equal(600000m, total);

        var orderDb = await _context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId);
        Assert.NotNull(orderDb);
        Assert.Equal(_usuarioA.Id, orderDb!.UserId);

        var invoiceDb = await _context.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId);
        Assert.NotNull(invoiceDb);
        Assert.Equal(orderId, invoiceDb!.OrderId);
        Assert.Equal("pagada", invoiceDb.Estado);

        var productUpdated = await _context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal(8, productUpdated.Stock);
    }

    [Fact]
    public async Task Checkout_TarjetaLuhnInvalida_Retorna400YNoCreaOrden()
    {
        var product = await CrearProductoAsync("Gafas Sol Luhn", 200000m, 5);
        var controller = CrearCheckoutController(_usuarioA.Id);

        var request = new MobileCheckoutRequest
        {
            Items = new List<MobileCheckoutItemRequest>
            {
                new() { ProductId = product.Id, Cantidad = 1 }
            },
            NumeroTarjeta = "4111 1111 1111 1112",
            NombreTarjeta = "Camilo Suarez",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Calle 45 # 12-34"
        };

        var actionResult = await controller.Checkout(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        Assert.Equal(400, badRequest.StatusCode);
        Assert.False(await _context.Orders.AnyAsync(o => o.UserId == _usuarioA.Id));

        var productDb = await _context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal(5, productDb.Stock);
    }

    [Fact]
    public async Task Checkout_TarjetaTerminadaEn9_Retorna400RechazadaYRevierteStock()
    {
        var product = await CrearProductoAsync("Lentes Rechazo 9", 250000m, 4);
        var controller = CrearCheckoutController(_usuarioA.Id);

        var request = new MobileCheckoutRequest
        {
            Items = new List<MobileCheckoutItemRequest>
            {
                new() { ProductId = product.Id, Cantidad = 1 }
            },
            NumeroTarjeta = "4000 0000 0000 0119",
            NombreTarjeta = "Camilo Suarez",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Calle 45 # 12-34"
        };

        var actionResult = await controller.Checkout(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(badRequest.Value));
        var msg = json.RootElement.GetProperty("message").GetString() ?? string.Empty;

        Assert.Contains("rechaz", msg, StringComparison.OrdinalIgnoreCase);
        Assert.False(await _context.Orders.AnyAsync(o => o.UserId == _usuarioA.Id));
        Assert.False(await _context.Invoices.AnyAsync());

        var productDb = await _context.Products.AsNoTracking().FirstAsync(p => p.Id == product.Id);
        Assert.Equal(4, productDb.Stock);
    }

    [Fact]
    public async Task Checkout_SinStock_Retorna400ConFailedProductIdYNombre()
    {
        var product = await CrearProductoAsync("Montura Escasa", 190000m, 1);
        var controller = CrearCheckoutController(_usuarioA.Id);

        var request = new MobileCheckoutRequest
        {
            Items = new List<MobileCheckoutItemRequest>
            {
                new() { ProductId = product.Id, Cantidad = 3 }
            },
            NumeroTarjeta = "4111 1111 1111 1111",
            NombreTarjeta = "Camilo Suarez",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Calle 45 # 12-34"
        };

        var actionResult = await controller.Checkout(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(badRequest.Value));
        var root = json.RootElement;

        Assert.Equal(product.Id, root.GetProperty("failedProductId").GetInt32());
        Assert.Equal("Montura Escasa", root.GetProperty("nombre").GetString());
        Assert.False(await _context.Orders.AnyAsync(o => o.UserId == _usuarioA.Id));
    }

    [Fact]
    public async Task FacturaDetalleYPdf_OtroUsuario_Retorna404_YPropietarioGeneraPdfValido()
    {
        var product = await CrearProductoAsync("Lente Certificado DIAN", 420000m, 5);
        var checkoutController = CrearCheckoutController(_usuarioA.Id);

        var okCheckout = Assert.IsType<OkObjectResult>(await checkoutController.Checkout(new MobileCheckoutRequest
        {
            Items = new List<MobileCheckoutItemRequest>
            {
                new() { ProductId = product.Id, Cantidad = 1 }
            },
            NumeroTarjeta = "4111 1111 1111 1111",
            NombreTarjeta = "Camilo Suarez",
            Expiracion = "12/30",
            Cvv = "123",
            DireccionEnvio = "Carrera 7 # 10-20"
        }));

        using var checkoutJson = JsonDocument.Parse(JsonSerializer.Serialize(okCheckout.Value));
        var invoiceId = checkoutJson.RootElement.GetProperty("invoiceId").GetInt32();
        var numeroFactura = checkoutJson.RootElement.GetProperty("numeroFactura").GetString()!;

        // Usuario B intenta acceder a la factura de Usuario A -> 404
        var controllerB = CrearInvoicesController(_usuarioB.Id);
        Assert.IsType<NotFoundObjectResult>(await controllerB.GetDetalle(invoiceId));
        Assert.IsType<NotFoundObjectResult>(await controllerB.GetPdf(invoiceId));

        // Usuario A sí puede ver el detalle y descargar el PDF
        var controllerA = CrearInvoicesController(_usuarioA.Id);
        var detalleResult = Assert.IsType<OkObjectResult>(await controllerA.GetDetalle(invoiceId));
        using var detalleJson = JsonDocument.Parse(JsonSerializer.Serialize(detalleResult.Value));
        Assert.Equal(numeroFactura, detalleJson.RootElement.GetProperty("numeroFactura").GetString());
        Assert.Equal(1, detalleJson.RootElement.GetProperty("items").GetArrayLength());

        var pdfResult = Assert.IsType<FileContentResult>(await controllerA.GetPdf(invoiceId));
        Assert.Equal("application/pdf", pdfResult.ContentType);
        Assert.Equal($"{numeroFactura}.pdf", pdfResult.FileDownloadName);
        Assert.True(pdfResult.FileContents.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdfResult.FileContents, 0, 4));
    }
}
