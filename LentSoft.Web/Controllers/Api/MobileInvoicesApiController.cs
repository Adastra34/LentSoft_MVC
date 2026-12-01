using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LentSoft.Web.Data;
using LentSoft.Web.Services;

namespace LentSoft.Web.Controllers.Api;

[ApiController]
[Route("api/invoices")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class MobileInvoicesApiController : ControllerBase
{
    private readonly LentSoftDbContext _context;
    private readonly IPdfInvoiceService _pdfInvoiceService;
    private readonly IConfiguration _configuration;

    public MobileInvoicesApiController(
        LentSoftDbContext context,
        IPdfInvoiceService pdfInvoiceService,
        IConfiguration configuration)
    {
        _context = context;
        _pdfInvoiceService = pdfInvoiceService;
        _configuration = configuration;
    }

    private int GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : 0;
    }

    [HttpGet("{id:int}/detalle")]
    public async Task<IActionResult> GetDetalle(int id)
    {
        var userId = GetCurrentUserId();
        if (userId <= 0) return Unauthorized();

        var data = await _context.Invoices
            .AsNoTracking()
            .Where(i => i.Id == id && i.Activo && i.Order != null && i.Order.UserId == userId)
            .Select(i => new
            {
                i.Id,
                i.NumeroFactura,
                i.OrderId,
                i.Estado,
                i.FechaEmision,
                i.FechaPago,
                i.MetodoPago,
                i.Subtotal,
                i.Impuestos,
                i.Total,
                i.CUFE,
                i.ResolucionDianNumero,
                i.RangoAutorizadoDesde,
                i.RangoAutorizadoHasta,
                ClienteNombre = i.Order!.User != null ? (i.Order.User.Nombre + " " + i.Order.User.Apellido).Trim() : "Cliente",
                TipoDocumento = i.Order.User != null ? i.Order.User.TipoDocumento : string.Empty,
                NumeroDocumento = i.Order.User != null ? i.Order.User.NumeroDocumento : string.Empty,
                ClienteEmail = i.Order.User != null ? i.Order.User.Email : null,
                ClienteTelefono = i.Order.User != null ? i.Order.User.Telefono : null,
                DireccionEnvio = i.Order.DireccionEnvio,
                Items = i.Order.OrderItems.Select(oi => new
                {
                    ProductoNombre = oi.Product != null ? oi.Product.Nombre : ("Producto #" + oi.ProductId),
                    oi.Cantidad,
                    oi.PrecioUnitario,
                    PorcentajeIva = oi.Product != null && oi.Product.PorcentajeIva >= 0 ? oi.Product.PorcentajeIva : 19.00m
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (data == null)
        {
            return NotFound(new { message = "Factura no encontrada." });
        }

        var nitConfig = _configuration["Facturacion:NitEmisor"];
        var nitEmisor = string.IsNullOrWhiteSpace(nitConfig) || nitConfig == "9001234567"
            ? "900.123.456-7"
            : nitConfig;

        var itemsDto = data.Items.Select(item =>
        {
            var desglose = FacturaCalculo.DesglosarLinea(item.PrecioUnitario, item.Cantidad, item.PorcentajeIva);
            var precioUnitarioBase = item.Cantidad > 0
                ? Math.Round(desglose.BaseLinea / item.Cantidad, 2, MidpointRounding.AwayFromZero)
                : 0m;

            return new
            {
                producto = item.ProductoNombre,
                cantidad = item.Cantidad,
                precioUnitario = Math.Round(item.PrecioUnitario, 2, MidpointRounding.AwayFromZero),
                precioUnitarioBase,
                porcentajeIva = Math.Round(item.PorcentajeIva, 2, MidpointRounding.AwayFromZero),
                baseGravable = Math.Round(desglose.BaseLinea, 2, MidpointRounding.AwayFromZero),
                iva = Math.Round(desglose.IvaLinea, 2, MidpointRounding.AwayFromZero),
                totalLinea = Math.Round(desglose.TotalLinea, 2, MidpointRounding.AwayFromZero)
            };
        }).ToList();

        var estadoDisplay = string.IsNullOrWhiteSpace(data.Estado)
            ? "Pendiente"
            : char.ToUpper(data.Estado[0]) + data.Estado.Substring(1).ToLower();

        return Ok(new
        {
            id = data.Id,
            numeroFactura = data.NumeroFactura,
            orderId = data.OrderId,
            estado = estadoDisplay,
            estadoRaw = data.Estado.ToLower(),
            fechaEmision = data.FechaEmision,
            fechaPago = data.FechaPago,
            metodoPago = data.MetodoPago,
            emisorNombre = "LENTSOFT OPTOMETRÍA S.A.S.",
            emisorNit = nitEmisor,
            emisorDireccion = "Calle Principal # 12-34, Bogotá D.C. - Colombia",
            emisorTelefono = "+57 (601) 555-0199",
            emisorCorreo = "facturacion@lentsoft.com",
            clienteNombre = data.ClienteNombre,
            clienteDocumento = $"{data.TipoDocumento} {data.NumeroDocumento}".Trim(),
            clienteEmail = data.ClienteEmail,
            clienteTelefono = data.ClienteTelefono,
            direccionEnvio = data.DireccionEnvio,
            items = itemsDto,
            subtotal = Math.Round(data.Subtotal, 2, MidpointRounding.AwayFromZero),
            impuestos = Math.Round(data.Impuestos, 2, MidpointRounding.AwayFromZero),
            total = Math.Round(data.Total, 2, MidpointRounding.AwayFromZero),
            cufe = data.CUFE,
            resolucionDianNumero = data.ResolucionDianNumero,
            rangoAutorizadoDesde = data.RangoAutorizadoDesde,
            rangoAutorizadoHasta = data.RangoAutorizadoHasta
        });
    }

    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> GetPdf(int id)
    {
        var userId = GetCurrentUserId();
        if (userId <= 0) return Unauthorized();

        var invoice = await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Order)
                .ThenInclude(o => o!.User)
            .Include(i => i.Order)
                .ThenInclude(o => o!.OrderItems)
                    .ThenInclude(oi => oi.Product)
            .FirstOrDefaultAsync(i => i.Id == id && i.Activo && i.Order != null && i.Order.UserId == userId);

        if (invoice == null)
        {
            return NotFound(new { message = "Factura no encontrada." });
        }

        var bytes = _pdfInvoiceService.GenerateInvoicePdf(invoice);
        return File(bytes, "application/pdf", $"{invoice.NumeroFactura}.pdf");
    }
}
