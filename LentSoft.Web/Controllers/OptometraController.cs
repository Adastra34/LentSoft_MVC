using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LentSoft.Web.Data;
using LentSoft.Web.Models.DTOs;
using LentSoft.Web.Models.ViewModels;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Services;

namespace LentSoft.Web.Controllers;

[Authorize(Roles = "optometra")]
public class OptometraController : Controller
{
    private readonly LentSoftDbContext _context;
    private readonly IPdfRecetaService _pdfRecetaService;
    private readonly IVentasService? _ventasService;
    private readonly IPasswordResetTokenService? _tokenService;
    private readonly IEmailService? _emailService;
    private readonly ILogger<OptometraController>? _logger;

    public OptometraController(
        LentSoftDbContext context,
        IPdfRecetaService? pdfRecetaService = null,
        IVentasService? ventasService = null,
        IPasswordResetTokenService? tokenService = null,
        IEmailService? emailService = null,
        ILogger<OptometraController>? logger = null)
    {
        _context = context;
        _pdfRecetaService = pdfRecetaService ?? new PdfRecetaService();
        _ventasService = ventasService;
        _tokenService = tokenService;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(
        string section = "dashboard", 
        int? detalleId = null,
        int? pacienteTimelineId = null)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var usuario = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

        var now = DateTime.UtcNow;
        var inicioMes = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var ahoraColombia = Appointment.ObtenerHoraActualColombia();
        var hoy = ahoraColombia.Date;

        var citas = await _context.Appointments
            .AsNoTracking()
            .Where(a => a.Activo)
            .Include(a => a.User)
            .Include(a => a.Optometra)
            .OrderByDescending(a => a.FechaHora)
            .ToListAsync();

        var pacientes = await _context.Users
            .AsNoTracking()
            .Where(u => u.Role == "usuario" && u.Activo)
            .OrderBy(u => u.Nombre)
            .ToListAsync();

        var historiales = await _context.HistorialesClinicos
            .AsNoTracking()
            .Where(h => h.Activo)
            .Include(h => h.User)
            .Include(h => h.Optometra)
            .OrderByDescending(h => h.Fecha)
            .ToListAsync();

        var examenes = await _context.ExamenesVisuales
            .AsNoTracking()
            .Where(e => e.Activo)
            .Include(e => e.User)
            .Include(e => e.Optometra)
            .OrderByDescending(e => e.Fecha)
            .ToListAsync();

        var formulas = await _context.FormulasOpticas
            .AsNoTracking()
            .Where(f => f.Activo)
            .Include(f => f.User)
            .Include(f => f.Optometra)
            .OrderByDescending(f => f.Fecha)
            .ToListAsync();

        var proximaCitaObj = citas
            .Where(c => c.FechaHora >= ahoraColombia && !c.Estado.Equals("cancelada", StringComparison.OrdinalIgnoreCase) && !c.Estado.Equals("completada", StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.FechaHora)
            .FirstOrDefault() ?? citas
            .Where(c => !c.Estado.Equals("cancelada", StringComparison.OrdinalIgnoreCase) && !c.Estado.Equals("completada", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.FechaHora)
            .FirstOrDefault();

        string proximaCitaStr = proximaCitaObj != null
            ? proximaCitaObj.FechaHora.ToString("dd MMM", new System.Globalization.CultureInfo("es-ES"))
            : "Sin citas";

        List<Product> productosDisponibles = new();
        Dictionary<int, SalesOrder> pedidosPorFormula = new();

        if (string.Equals(section, "formulas", StringComparison.OrdinalIgnoreCase))
        {
            productosDisponibles = await _context.Products
                .AsNoTracking()
                .Where(p => p.Activo && p.Stock > 0)
                .OrderBy(p => p.Nombre)
                .ToListAsync();

            var formulaIds = formulas.Select(f => f.Id).ToList();
            if (formulaIds.Any())
            {
                var pedidos = await _context.SalesOrders
                    .AsNoTracking()
                    .Where(o => o.Activo && o.Estado != "cancelado" && o.FormulaOpticaId != null && formulaIds.Contains(o.FormulaOpticaId.Value))
                    .ToListAsync();

                pedidosPorFormula = pedidos
                    .GroupBy(p => p.FormulaOpticaId!.Value)
                    .ToDictionary(g => g.Key, g => g.First());
            }
        }

        var viewModel = new DashboardOptometraViewModel
        {
            TotalPacientes = pacientes.Count,
            CitasHoy = citas.Count(c => c.FechaHora.Date == hoy),
            CitasPendientes = citas.Count(c => c.Estado.Equals("pendiente", StringComparison.OrdinalIgnoreCase)),
            ExamenesEsteMes = examenes.Count(e => e.Fecha >= inicioMes),
            TotalExamenes = examenes.Count,
            TotalFormulas = formulas.Count,
            ProximaCitaFecha = proximaCitaStr,
            Pacientes = pacientes,
            Citas = citas,
            UsuarioActual = usuario,
            HistorialClinico = historiales,
            ExamenesVisuales = examenes,
            FormulasOpticas = formulas,
            ProductosDisponibles = productosDisponibles,
            PedidosPorFormula = pedidosPorFormula,
            ActiveSection = section
        };

        if (pacienteTimelineId.HasValue)
        {
            viewModel.PacienteTimelineId = pacienteTimelineId.Value;
            viewModel.PacienteTimeline = pacientes.FirstOrDefault(p => p.Id == pacienteTimelineId.Value)
                ?? await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == pacienteTimelineId.Value);
            viewModel.LineaDeTiempo = await ObtenerHistorialCompletoAsync(pacienteTimelineId.Value);
        }

        ViewBag.DetalleId = detalleId;
        ViewBag.Optometras = await _context.Users
            .AsNoTracking()
            .Where(u => u.Role == "optometra" && u.Activo)
            .OrderBy(u => u.Nombre)
            .ToListAsync();
        return View("~/Views/Dashboard/Optometra.cshtml", viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAppointmentStatus(int id, string estado)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(estado) || !Appointment.EstadosValidos.Contains(estado, StringComparer.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Estado no válido. Los valores permitidos son: pendiente, confirmada, completada, cancelada.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            var cita = await _context.Appointments.FindAsync(id);
            if (cita == null || !cita.Activo)
            {
                TempData["ErrorMessage"] = "Cita no encontrada.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            var nuevoEstado = estado.Trim().ToLower();

            // (b) No permitir cambiar el estado de una cita completada a otro
            if (cita.Estado.Equals("completada", StringComparison.OrdinalIgnoreCase) && nuevoEstado != "completada")
            {
                TempData["ErrorMessage"] = "No se puede cambiar el estado de una cita completada.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            // (c) Si el nuevo estado no es cancelada y la cita estaba cancelada, validar disponibilidad
            if (cita.Estado.Equals("cancelada", StringComparison.OrdinalIgnoreCase) && nuevoEstado != "cancelada")
            {
                var optId = cita.OptometraId ?? int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
                var disponible = await Appointment.HayDisponibilidad(_context, optId, cita.FechaHora, cita.Id);
                if (!disponible)
                {
                    TempData["ErrorMessage"] = "No es posible reactivar la cita: el horario ya está ocupado por otra cita.";
                    return RedirectToAction("Index", new { section = "citas" });
                }
            }

            cita.Estado = nuevoEstado;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Estado de cita actualizado.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar la cita {Id}", id);
            TempData["ErrorMessage"] = "Error al actualizar la cita.";
        }

        return RedirectToAction("Index", new { section = "citas" });
    }

    // ── CRUD Historial Clínico ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateHistorial(HistorialClinico model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Error al crear el historial clínico. Por favor verifica los datos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "historial" });
        }

        try
        {
            model.OptometraId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            model.FechaCreacion = DateTime.UtcNow;
            model.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
            _context.HistorialesClinicos.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Historial clínico creado exitosamente.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al crear el historial clínico");
            TempData["ErrorMessage"] = "Error al crear el historial clínico.";
        }

        return RedirectToAction("Index", new { section = "historial" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditHistorial(HistorialClinico model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del historial no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "historial" });
        }

        try
        {
            var existing = await _context.HistorialesClinicos.FindAsync(model.Id);
            if (existing != null)
            {
                existing.UserId = model.UserId;
                existing.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
                existing.Diagnostico = model.Diagnostico;
                existing.Tratamiento = model.Tratamiento;
                existing.Antecedentes = model.Antecedentes;
                existing.ExamenesRealizados = model.ExamenesRealizados;
                existing.Observaciones = model.Observaciones;
                existing.Estado = model.Estado;
                existing.EsferaOD = model.EsferaOD;
                existing.CilindroOD = model.CilindroOD;
                existing.EjeOD = model.EjeOD;
                existing.EsferaOI = model.EsferaOI;
                existing.CilindroOI = model.CilindroOI;
                existing.EjeOI = model.EjeOI;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Historial clínico actualizado exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se encontró el registro a editar.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar el historial clínico {Id}", model.Id);
            TempData["ErrorMessage"] = "Error al actualizar el historial clínico.";
        }

        return RedirectToAction("Index", new { section = "historial" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteHistorial(int id)
    {
        try
        {
            var existing = await _context.HistorialesClinicos.FindAsync(id);
            if (existing != null)
            {
                existing.Activo = false;
                _context.HistorialesClinicos.Update(existing);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Historial clínico eliminado exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "Registro no encontrado.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al eliminar el historial clínico {Id}", id);
            TempData["ErrorMessage"] = "Error al eliminar el historial clínico.";
        }

        return RedirectToAction("Index", new { section = "historial" });
    }

    // ── CRUD Examen Visual ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateExamen(ExamenVisual model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (string.IsNullOrWhiteSpace(model.Resultado))
        {
            model.Resultado = string.IsNullOrWhiteSpace(model.Diagnostico) ? "Examen Clínico Visual" : model.Diagnostico;
            ModelState.Remove("Resultado");
        }
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Error al registrar el examen visual.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "examenes" });
        }

        if (model.Fecha.Date > DateTime.Today)
        {
            TempData["ErrorMessage"] = "La fecha del examen no puede ser una fecha futura.";
            return RedirectToAction("Index", new { section = "examenes" });
        }

        try
        {
            model.OptometraId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            model.FechaCreacion = DateTime.UtcNow;
            model.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
            _context.ExamenesVisuales.Add(model);
            await _context.SaveChangesAsync();

            // Auto-crear entrada en Historial Médico
            var nuevoHistorial = new HistorialClinico
            {
                UserId = model.UserId,
                OptometraId = model.OptometraId,
                Fecha = model.Fecha,
                Diagnostico = model.Diagnostico,
                Tratamiento = string.IsNullOrWhiteSpace(model.Tratamiento) ? $"Ver examen visual del {model.Fecha:dd/MM/yyyy}" : model.Tratamiento,
                Antecedentes = null,
                ExamenesRealizados = model.TipoExamen,
                Observaciones = model.Observaciones,
                Estado = "Activo",
                FechaCreacion = DateTime.UtcNow,
                Activo = true,
                EsferaOD = model.EsferaOD,
                CilindroOD = model.CilindroOD,
                EjeOD = model.EjeOD,
                EsferaOI = model.EsferaOI,
                CilindroOI = model.CilindroOI,
                EjeOI = model.EjeOI
            };
            _context.HistorialesClinicos.Add(nuevoHistorial);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Examen visual registrado exitosamente.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al registrar el examen visual para el paciente {UserId}", model.UserId);
            TempData["ErrorMessage"] = "Error al registrar el examen visual.";
        }

        return RedirectToAction("Index", new { section = "examenes" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditExamen(ExamenVisual model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (string.IsNullOrWhiteSpace(model.Resultado))
        {
            model.Resultado = string.IsNullOrWhiteSpace(model.Diagnostico) ? "Examen Clínico Visual" : model.Diagnostico;
            ModelState.Remove("Resultado");
        }
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del examen no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "examenes" });
        }

        if (model.Fecha.Date > DateTime.Today)
        {
            TempData["ErrorMessage"] = "La fecha del examen no puede ser una fecha futura.";
            return RedirectToAction("Index", new { section = "examenes" });
        }

        try
        {
            var existing = await _context.ExamenesVisuales.FindAsync(model.Id);
            if (existing != null)
            {
                existing.UserId = model.UserId;
                existing.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
                existing.TipoExamen = model.TipoExamen;
                existing.OjoDerecho = model.OjoDerecho;
                existing.OjoIzquierdo = model.OjoIzquierdo;
                existing.Resultado = model.Resultado;
                existing.TonometriaOD = model.TonometriaOD;
                existing.TonometriaOI = model.TonometriaOI;
                existing.EsferaOD = model.EsferaOD;
                existing.CilindroOD = model.CilindroOD;
                existing.EjeOD = model.EjeOD;
                existing.AdicionOD = model.AdicionOD;
                existing.EsferaOI = model.EsferaOI;
                existing.CilindroOI = model.CilindroOI;
                existing.EjeOI = model.EjeOI;
                existing.AdicionOI = model.AdicionOI;
                existing.SegmentoAnterior = model.SegmentoAnterior;
                existing.SegmentoPosterior = model.SegmentoPosterior;
                existing.Diagnostico = model.Diagnostico;
                existing.Tratamiento = model.Tratamiento;
                existing.Observaciones = model.Observaciones;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Examen visual actualizado exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se encontró el registro a editar.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar el examen visual {Id}", model.Id);
            TempData["ErrorMessage"] = "Error al actualizar el examen visual.";
        }

        return RedirectToAction("Index", new { section = "examenes" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteExamen(int id)
    {
        try
        {
            var existing = await _context.ExamenesVisuales.FindAsync(id);
            if (existing != null)
            {
                existing.Activo = false;
                _context.ExamenesVisuales.Update(existing);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Examen visual eliminado exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "Registro no encontrado.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al eliminar el examen visual {Id}", id);
            TempData["ErrorMessage"] = "Error al eliminar el examen visual.";
        }

        return RedirectToAction("Index", new { section = "examenes" });
    }

    // ── CRUD Fórmula Óptica ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateFormula(FormulaOptica model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Error al crear la fórmula óptica.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "formulas" });
        }

        try
        {
            model.OptometraId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            model.FechaCreacion = DateTime.UtcNow;
            model.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
            _context.FormulasOpticas.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Fórmula óptica creada exitosamente.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al registrar la fórmula óptica para el paciente {UserId}", model.UserId);
            TempData["ErrorMessage"] = "Error al crear la fórmula óptica.";
        }

        return RedirectToAction("Index", new { section = "formulas" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditFormula(FormulaOptica model)
    {
        ModelState.Remove("User");
        ModelState.Remove("Optometra");
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos de la fórmula no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "formulas" });
        }

        try
        {
            var existing = await _context.FormulasOpticas.FindAsync(model.Id);
            if (existing != null)
            {
                existing.UserId = model.UserId;
                existing.Fecha = DateTime.SpecifyKind(model.Fecha, DateTimeKind.Utc);
                existing.EsferaOD = model.EsferaOD;
                existing.CilindroOD = model.CilindroOD;
                existing.EjeOD = model.EjeOD;
                existing.EsferaOI = model.EsferaOI;
                existing.CilindroOI = model.CilindroOI;
                existing.EjeOI = model.EjeOI;
                existing.AdicionOD = model.AdicionOD;
                existing.AdicionOI = model.AdicionOI;
                existing.Observaciones = model.Observaciones;
                existing.TipoLente = model.TipoLente;
                existing.DistanciaPupilar = model.DistanciaPupilar;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Fórmula óptica actualizada exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se encontró el registro a editar.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar la fórmula óptica {Id}", model.Id);
            TempData["ErrorMessage"] = "Error al actualizar la fórmula óptica.";
        }

        return RedirectToAction("Index", new { section = "formulas" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFormula(int id)
    {
        try
        {
            var existing = await _context.FormulasOpticas.FindAsync(id);
            if (existing != null)
            {
                existing.Activo = false;
                _context.FormulasOpticas.Update(existing);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Fórmula óptica eliminada exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "Registro no encontrado.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al eliminar la fórmula óptica {Id}", id);
            TempData["ErrorMessage"] = "Error al eliminar la fórmula óptica.";
        }

        return RedirectToAction("Index", new { section = "formulas" });
    }

    /// <summary>
    /// Genera una orden de pedido de venta (SalesOrder) vinculada a una fórmula óptica de un paciente.
    /// Valida vigencia, disponibilidad de stock, evita duplicados accidentales y registra el pedido en Inventario.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearPedidoDesdeFormula(
        int formulaId,
        int productId,
        int cantidad,
        string? notas = null,
        [FromServices] IVentasService? ventasService = null)
    {
        bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                      || (Request.Headers.Accept.ToString()?.Contains("application/json") ?? false);

        IActionResult Responder(bool success, string message, bool warning = false, int? id = null, string? numeroPedido = null)
        {
            if (isAjax)
            {
                return Json(new { success, message, warning, id, numeroPedido });
            }

            if (success)
            {
                TempData["SuccessMessage"] = message;
            }
            else if (warning)
            {
                TempData["WarningMessage"] = message;
            }
            else
            {
                TempData["ErrorMessage"] = message;
            }

            return RedirectToAction("Index", new { section = "formulas" });
        }

        if (productId <= 0)
        {
            return Responder(false, "Debe seleccionar un producto válido del catálogo.");
        }

        if (cantidad < 1 || cantidad > 10000)
        {
            return Responder(false, "La cantidad debe estar entre 1 y 10.000 unidades.");
        }

        var formula = await _context.FormulasOpticas
            .Include(f => f.User)
            .Include(f => f.Optometra)
            .FirstOrDefaultAsync(f => f.Id == formulaId && f.Activo);

        if (formula == null)
        {
            return Responder(false, "La fórmula óptica no fue encontrada o se encuentra inactiva.");
        }

        if (formula.Estado == "Vencida")
        {
            return Responder(false, "La fórmula está vencida; no se puede generar el pedido.");
        }

        // Evitar duplicados accidentales: si ya existe un pedido activo para esta misma fórmula
        var pedidoExistente = await _context.SalesOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.FormulaOpticaId == formulaId && o.Activo && o.Estado != "cancelado");

        if (pedidoExistente != null)
        {
            return Responder(false, $"Ya existe un pedido para esta fórmula (#{pedidoExistente.NumeroPedido})", warning: true, id: pedidoExistente.Id, numeroPedido: pedidoExistente.NumeroPedido);
        }

        var pacienteNombre = formula.User?.NombreCompleto ?? "Paciente N/A";
        var optometraNombre = formula.Optometra?.NombreCompleto ?? "Optómetra N/A";

        var notaDetalle = $"Fórmula #FOR-{formula.Id:D4} · Paciente: {pacienteNombre} · Optómetra: {optometraNombre}";
        if (!string.IsNullOrWhiteSpace(notas))
        {
            notaDetalle += $" · {notas.Trim()}";
        }
        if (notaDetalle.Length > 500)
        {
            notaDetalle = notaDetalle.Substring(0, 500);
        }

        var dto = new CrearPedidoVentaDTO
        {
            ClienteNombre = pacienteNombre,
            ProductId = productId,
            Cantidad = cantidad,
            Estado = "Pendiente",
            Notas = notaDetalle
        };

        var service = ventasService ?? _ventasService ?? HttpContext.RequestServices.GetRequiredService<IVentasService>();
        var responsable = User.FindFirstValue(ClaimTypes.Name) ?? User.Identity?.Name ?? optometraNombre;

        var resultado = await service.CrearPedidoVentaAsync(dto, responsable, formulaId);

        if (!resultado.Exito)
        {
            return Responder(false, resultado.Mensaje ?? "No se pudo registrar el pedido.");
        }

        string? numeroPedido = null;
        if (resultado.PedidoId.HasValue)
        {
            numeroPedido = await _context.SalesOrders
                .Where(o => o.Id == resultado.PedidoId.Value)
                .Select(o => o.NumeroPedido)
                .FirstOrDefaultAsync();
        }

        return Responder(true, resultado.Mensaje ?? "Pedido generado exitosamente desde la fórmula.", id: resultado.PedidoId, numeroPedido: numeroPedido);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadRecetaPdf(int id)
    {
        var formula = await _context.FormulasOpticas
            .AsNoTracking()
            .Include(f => f.User)
            .Include(f => f.Optometra)
            .FirstOrDefaultAsync(f => f.Id == id && f.Activo);

        if (formula == null)
        {
            TempData["ErrorMessage"] = "Fórmula óptica no encontrada.";
            return RedirectToAction("Index", new { section = "formulas" });
        }

        try
        {
            var pdfBytes = _pdfRecetaService.GenerateRecetaPdf(formula);
            var rawPaciente = formula.User?.NombreCompleto ?? "Paciente";
            var cleanPaciente = SanitizeForFilename(rawPaciente);
            var numFormula = $"FOR-{formula.Id}";
            var filename = $"Receta_{cleanPaciente}_{numFormula}.pdf";

            return File(pdfBytes, "application/pdf", filename);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al generar el PDF de la receta para la fórmula {Id}", id);
            TempData["ErrorMessage"] = "Error al generar el PDF de la receta.";
            return RedirectToAction("Index", new { section = "formulas" });
        }
    }

    private static string SanitizeForFilename(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "Paciente";

        var normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
            if (unicodeCategory != UnicodeCategory.NonSpacingMark)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else if (char.IsWhiteSpace(c))
                {
                    sb.Append('_');
                }
            }
        }

        var result = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        return string.IsNullOrEmpty(result) ? "Paciente" : result;
    }

    // ── CRUD Pacientes (Tarea 1) ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePaciente(PacienteFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del paciente no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "pacientes" });
        }

        try
        {
            var normalizedEmail = model.Email.Trim().ToLower();
            var normalizedDoc = model.NumeroDocumento.Trim();

            var existingEmail = await _context.Users.AnyAsync(u => u.Email == normalizedEmail);
            if (existingEmail)
            {
                TempData["ErrorMessage"] = "El correo ya está registrado.";
                return RedirectToAction("Index", new { section = "pacientes" });
            }

            var existingDoc = await _context.Users.AnyAsync(u => u.NumeroDocumento == normalizedDoc);
            if (existingDoc)
            {
                TempData["ErrorMessage"] = "El número de documento ya está registrado.";
                return RedirectToAction("Index", new { section = "pacientes" });
            }

            var tempPassword = GenerarContrasenaAleatoriaSegura(16);
            var passwordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword);

            var paciente = new User
            {
                Nombre = model.Nombre.Trim(),
                Apellido = model.Apellido.Trim(),
                Email = normalizedEmail,
                Telefono = model.Telefono?.Trim(),
                TipoDocumento = string.IsNullOrWhiteSpace(model.TipoDocumento) ? "CC" : model.TipoDocumento,
                NumeroDocumento = normalizedDoc,
                PasswordHash = passwordHash,
                Role = "usuario",
                FechaRegistro = DateTime.UtcNow,
                FechaNacimiento = model.FechaNacimiento.HasValue ? DateTime.SpecifyKind(model.FechaNacimiento.Value, DateTimeKind.Utc) : null,
                Genero = model.Genero,
                Direccion = model.Direccion,
                EPS = model.EPS,
                EstadoPaciente = string.IsNullOrWhiteSpace(model.EstadoPaciente) ? "Activo" : model.EstadoPaciente,
                ObservacionesPaciente = model.ObservacionesPaciente,
                Activo = true
            };

            _context.Users.Add(paciente);
            await _context.SaveChangesAsync();

            if (_tokenService != null && _emailService != null)
            {
                try
                {
                    var token = _tokenService.GenerateToken(paciente.Id, paciente.Email, paciente.PasswordHash);
                    var scheme = Request?.Scheme ?? "http";
                    var host = Request?.Host.Value ?? "localhost";
                    var resetLink = Url?.Action("ResetPassword", "Auth", new { token }, scheme)
                        ?? $"{scheme}://{host}/Auth/ResetPassword?token={token}";
                    await _emailService.SendPasswordResetEmailAsync(paciente.Email, resetLink);
                    TempData["SuccessMessage"] = "Paciente creado exitosamente. Se envió un enlace a su correo para establecer su contraseña.";
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Error al enviar correo de bienvenida para el paciente {Email}", paciente.Email);
                    TempData["SuccessMessage"] = "Paciente creado exitosamente, pero no se pudo enviar el correo de definición de contraseña.";
                }
            }
            else
            {
                TempData["SuccessMessage"] = "Paciente creado exitosamente.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al crear el paciente");
            TempData["ErrorMessage"] = "Error al crear el paciente.";
        }

        return RedirectToAction("Index", new { section = "pacientes" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPaciente(PacienteFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del paciente no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "pacientes" });
        }

        try
        {
            var normalizedEmail = model.Email.Trim().ToLower();
            var normalizedDoc = model.NumeroDocumento.Trim();

            var existingEmail = await _context.Users.AnyAsync(u => u.Id != model.Id && u.Email == normalizedEmail);
            if (existingEmail)
            {
                TempData["ErrorMessage"] = "El correo ya está registrado.";
                return RedirectToAction("Index", new { section = "pacientes" });
            }

            var existingDoc = await _context.Users.AnyAsync(u => u.Id != model.Id && u.NumeroDocumento == normalizedDoc);
            if (existingDoc)
            {
                TempData["ErrorMessage"] = "El número de documento ya está registrado.";
                return RedirectToAction("Index", new { section = "pacientes" });
            }

            var paciente = await _context.Users.FindAsync(model.Id);
            if (paciente != null && paciente.Role == "usuario")
            {
                paciente.Nombre = model.Nombre.Trim();
                paciente.Apellido = model.Apellido.Trim();
                paciente.Email = normalizedEmail;
                paciente.Telefono = model.Telefono?.Trim();
                paciente.TipoDocumento = string.IsNullOrWhiteSpace(model.TipoDocumento) ? paciente.TipoDocumento : model.TipoDocumento;
                paciente.NumeroDocumento = normalizedDoc;
                paciente.FechaNacimiento = model.FechaNacimiento.HasValue ? DateTime.SpecifyKind(model.FechaNacimiento.Value, DateTimeKind.Utc) : null;
                paciente.Genero = model.Genero;
                paciente.Direccion = model.Direccion;
                paciente.EPS = model.EPS;
                paciente.EstadoPaciente = model.EstadoPaciente ?? "Activo";
                paciente.ObservacionesPaciente = model.ObservacionesPaciente;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Datos del paciente actualizados exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se pudo actualizar el paciente.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar el paciente {Id}", model.Id);
            TempData["ErrorMessage"] = "Error al actualizar el paciente.";
        }

        return RedirectToAction("Index", new { section = "pacientes" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePaciente(int id)
    {
        try
        {
            var paciente = await _context.Users.FindAsync(id);
            if (paciente != null && paciente.Role == "usuario")
            {
                paciente.Activo = false;
                paciente.EstadoPaciente = "Inactivo";
                _context.Users.Update(paciente);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Paciente desactivado (Inactivo) exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se pudo desactivar el paciente.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al desactivar el paciente {Id}", id);
            TempData["ErrorMessage"] = "Error al desactivar el paciente.";
        }

        return RedirectToAction("Index", new { section = "pacientes" });
    }

    // ── Citas (Tarea 2) ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAppointment(AppointmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos de la cita no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "citas" });
        }

        // 1. Validar fecha futura según hora Colombia
        var fechaHoraCol = model.FechaHora.Kind == DateTimeKind.Utc
            ? TimeZoneInfo.ConvertTimeFromUtc(model.FechaHora, Appointment.ObtenerZonaHorariaColombia())
            : model.FechaHora;

        if (fechaHoraCol <= Appointment.ObtenerHoraActualColombia())
        {
            TempData["ErrorMessage"] = "La fecha y hora de la cita debe ser futura.";
            return RedirectToAction("Index", new { section = "citas" });
        }

        // 2. Validar horario laboral
        if (!Appointment.EsHorarioLaboral(model.FechaHora))
        {
            TempData["ErrorMessage"] = "Las citas solo pueden agendarse de lunes a sábado, entre 8:00 a.m. y 6:00 p.m.";
            return RedirectToAction("Index", new { section = "citas" });
        }

        var optId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // 2. Validar disponibilidad del optómetra
        if (!await Appointment.HayDisponibilidad(_context, optId, model.FechaHora))
        {
            TempData["ErrorMessage"] = "El optómetra ya tiene una cita agendada en ese horario. Por favor elige otro horario.";
            return RedirectToAction("Index", new { section = "citas" });
        }

        try
        {
            var appointment = new Appointment
            {
                UserId = model.UserId,
                OptometraId = optId,
                Servicio = model.Servicio.Trim(),
                FechaHora = DateTime.SpecifyKind(model.FechaHora, DateTimeKind.Utc),
                Notas = model.Notas?.Trim(),
                Estado = string.IsNullOrWhiteSpace(model.Estado) ? "pendiente" : model.Estado,
                FechaCreacion = DateTime.UtcNow,
                Activo = true
            };
            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Cita programada exitosamente.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al programar la cita");
            TempData["ErrorMessage"] = "Error al programar la cita.";
        }

        return RedirectToAction("Index", new { section = "citas" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAppointment(AppointmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos de la cita no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "citas" });
        }

        // Validación de Estado contra Appointment.EstadosValidos
        if (string.IsNullOrWhiteSpace(model.Estado) || !Appointment.EstadosValidos.Contains(model.Estado, StringComparer.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Estado no válido. Los valores permitidos son: pendiente, confirmada, completada, cancelada.";
            return RedirectToAction("Index", new { section = "citas" });
        }

        try
        {
            var appointment = await _context.Appointments.FindAsync(model.Id);
            if (appointment == null || !appointment.Activo)
            {
                TempData["ErrorMessage"] = "No se encontró la cita a editar.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            var nuevoEstadoNormalizado = model.Estado.Trim().ToLower();
            bool yaEstabaCompletada = appointment.Estado.Equals("completada", StringComparison.OrdinalIgnoreCase);

            // No permitir cambiar el estado de una cita ya completada
            if (yaEstabaCompletada && nuevoEstadoNormalizado != "completada")
            {
                TempData["ErrorMessage"] = "No se puede cambiar el estado de una cita completada.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            // Validar fecha futura y horario laboral salvo que la cita ya esté en el pasado (o completada) y no se cambie su fecha
            var ahoraColombia = Appointment.ObtenerHoraActualColombia();
            var existingFechaCol = appointment.FechaHora.Kind == DateTimeKind.Utc
                ? TimeZoneInfo.ConvertTimeFromUtc(appointment.FechaHora, Appointment.ObtenerZonaHorariaColombia())
                : appointment.FechaHora;
            var modelFechaCol = model.FechaHora.Kind == DateTimeKind.Utc
                ? TimeZoneInfo.ConvertTimeFromUtc(model.FechaHora, Appointment.ObtenerZonaHorariaColombia())
                : model.FechaHora;

            bool fechaNoCambio = appointment.FechaHora == model.FechaHora;

            if (!(yaEstabaCompletada && fechaNoCambio))
            {
                bool modelEsPasada = modelFechaCol <= ahoraColombia;
                if (modelEsPasada)
                {
                    bool yaEstabaEnElPasado = existingFechaCol <= ahoraColombia;
                    if (!(yaEstabaEnElPasado && fechaNoCambio))
                    {
                        TempData["ErrorMessage"] = "La fecha y hora de la cita debe ser futura.";
                        return RedirectToAction("Index", new { section = "citas" });
                    }
                }

                if (!Appointment.EsHorarioLaboral(model.FechaHora))
                {
                    TempData["ErrorMessage"] = "Las citas solo pueden agendarse de lunes a sábado, entre 8:00 a.m. y 6:00 p.m.";
                    return RedirectToAction("Index", new { section = "citas" });
                }
            }

            // 2. Validar disponibilidad del optómetra
            var optId = appointment.OptometraId ?? int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (!(yaEstabaCompletada && fechaNoCambio) && !await Appointment.HayDisponibilidad(_context, optId, model.FechaHora, appointment.Id))
            {
                TempData["ErrorMessage"] = "El optómetra ya tiene una cita agendada en ese horario. Por favor elige otro horario.";
                return RedirectToAction("Index", new { section = "citas" });
            }

            appointment.UserId = model.UserId;
            appointment.Servicio = model.Servicio.Trim();
            appointment.FechaHora = DateTime.SpecifyKind(model.FechaHora, DateTimeKind.Utc);
            appointment.Notas = model.Notas?.Trim();
            appointment.Estado = nuevoEstadoNormalizado;
            appointment.OptometraId = optId;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Cita actualizada exitosamente.";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar la cita {Id}", model.Id);
            TempData["ErrorMessage"] = "Error al actualizar la cita.";
        }

        return RedirectToAction("Index", new { section = "citas" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAppointment(int id)
    {
        try
        {
            var cita = await _context.Appointments.FindAsync(id);
            if (cita != null)
            {
                cita.Activo = false;
                _context.Appointments.Update(cita);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Cita eliminada exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "Cita no encontrada.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al eliminar la cita {Id}", id);
            TempData["ErrorMessage"] = "Error al eliminar la cita.";
        }

        return RedirectToAction("Index", new { section = "citas" });
    }

    // ── Perfil Profesional (Tarea 6) ──
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(OptometraProfileViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Datos del perfil no válidos.";
            TempData["ErrorMessage"] = firstError;
            return RedirectToAction("Index", new { section = "perfil" });
        }

        try
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _context.Users.FindAsync(userId);
            if (user != null)
            {
                user.Nombre = model.Nombre.Trim();
                user.Apellido = model.Apellido.Trim();
                user.Email = model.Email.Trim().ToLower();
                user.Telefono = model.Telefono?.Trim();
                user.RegistroMedico = model.RegistroMedico?.Trim();
                user.Universidad = model.Universidad?.Trim();
                user.EspecialidadDetalle = model.EspecialidadDetalle?.Trim();
                user.AniosExperiencia = model.AniosExperiencia;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Perfil actualizado exitosamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se pudo actualizar el perfil.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error al actualizar el perfil profesional");
            TempData["ErrorMessage"] = "Error al actualizar el perfil.";
        }

        return RedirectToAction("Index", new { section = "perfil" });
    }

    // ── Historial Detalle (Tarea 3) ──
    public IActionResult HistorialDetalle(int id)
    {
        return RedirectToAction("Index", new { section = "historial", detalleId = id });
    }
    // ── Reporte de Citas por Estado (Parte 4) ──
    [HttpGet]
    public async Task<IActionResult> ReporteCitas(DateTime? desde, DateTime? hasta)
    {
        var optometraId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var fechaInicio = desde ?? DateTime.UtcNow.AddMonths(-1);
        var fechaFin = hasta ?? DateTime.UtcNow;

        var resultados = new List<ReporteCitasEstadoDto>();
        if (_context.Database.IsSqlServer())
        {
            try
            {
                resultados = await _context.Database
                    .SqlQueryRaw<ReporteCitasEstadoDto>(
                        "EXEC sp_ReporteCitasPorEstado @FechaInicio = {0}, @FechaFin = {1}, @OptometraId = {2}",
                        fechaInicio, fechaFin, optometraId)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Error al ejecutar sp_ReporteCitasPorEstado, usando LINQ fallback");
                resultados = await _context.Appointments
                    .Where(a => a.Activo
                             && a.OptometraId == optometraId
                             && a.FechaHora >= fechaInicio
                             && a.FechaHora <= fechaFin)
                    .GroupBy(a => a.Estado)
                    .Select(g => new ReporteCitasEstadoDto { Estado = g.Key, Total = g.Count() })
                    .ToListAsync();
            }
        }
        else
        {
            resultados = await _context.Appointments
                .Where(a => a.Activo
                         && a.OptometraId == optometraId
                         && a.FechaHora >= fechaInicio
                         && a.FechaHora <= fechaFin)
                .GroupBy(a => a.Estado)
                .Select(g => new ReporteCitasEstadoDto { Estado = g.Key, Total = g.Count() })
                .ToListAsync();
        }

        ViewBag.ReporteCitas = resultados;
        ViewBag.ReporteDesde = fechaInicio;
        ViewBag.ReporteHasta = fechaFin;
        return RedirectToAction("Index", new { section = "reportes" });
    }

    // ── Historial Completo del Paciente (Parte 4) ──
    [HttpGet]
    public async Task<IActionResult> HistorialCompleto(int pacienteId)
    {
        return RedirectToAction("Index", new { section = "historial", pacienteTimelineId = pacienteId });
    }

    public async Task<List<HistorialCompletoDto>> ObtenerHistorialCompletoAsync(int pacienteId)
    {
        var resultados = new List<HistorialCompletoDto>();
        if (_context.Database.IsSqlServer())
        {
            try
            {
                resultados = await _context.Database
                    .SqlQueryRaw<HistorialCompletoDto>(
                        "EXEC sp_HistorialCompletoPaciente @PacienteId = {0}",
                        pacienteId)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Error al ejecutar sp_HistorialCompletoPaciente, usando LINQ fallback");
                resultados = await ObtenerHistorialCompletoLinqAsync(pacienteId);
            }
        }
        else
        {
            resultados = await ObtenerHistorialCompletoLinqAsync(pacienteId);
        }

        return resultados.OrderByDescending(r => r.Fecha).ToList();
    }

    private static string GenerarContrasenaAleatoriaSegura(int longitud = 16)
    {
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$%^&*()-_=+";
        var bytes = new byte[longitud];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        var result = new char[longitud];
        for (int i = 0; i < longitud; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }

    [HttpGet]
    public async Task<IActionResult> GetUltimoExamenPorPaciente(int userId)
    {
        var examen = await _context.ExamenesVisuales
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Activo)
            .OrderByDescending(e => e.Fecha)
            .FirstOrDefaultAsync();

        if (examen == null)
        {
            return Json(new { encontrado = false });
        }

        return Json(new
        {
            encontrado = true,
            examen = new
            {
                id = examen.Id,
                fecha = examen.Fecha.ToString("yyyy-MM-dd"),
                esferaOD = examen.EsferaOD ?? "",
                cilindroOD = examen.CilindroOD ?? "",
                ejeOD = examen.EjeOD ?? "",
                esferaOI = examen.EsferaOI ?? "",
                cilindroOI = examen.CilindroOI ?? "",
                ejeOI = examen.EjeOI ?? ""
            }
        });
    }

    private async Task<List<HistorialCompletoDto>> ObtenerHistorialCompletoLinqAsync(int pacienteId)
    {
        var historiales = await _context.HistorialesClinicos
            .AsNoTracking()
            .Where(h => h.UserId == pacienteId && h.Activo)
            .Select(h => new HistorialCompletoDto
            {
                TipoRegistro = "Historial",
                Fecha = h.Fecha,
                Descripcion = h.Diagnostico ?? "Sin diagnóstico",
                Detalles = h.Observaciones
            }).ToListAsync();

        var examenes = await _context.ExamenesVisuales
            .AsNoTracking()
            .Where(e => e.UserId == pacienteId && e.Activo)
            .Select(e => new HistorialCompletoDto
            {
                TipoRegistro = "Examen",
                Fecha = e.Fecha,
                Descripcion = e.TipoExamen ?? "Examen visual",
                Detalles = e.Resultado
            }).ToListAsync();

        var formulas = await _context.FormulasOpticas
            .AsNoTracking()
            .Where(f => f.UserId == pacienteId && f.Activo)
            .Select(f => new HistorialCompletoDto
            {
                TipoRegistro = "Formula",
                Fecha = f.Fecha,
                Descripcion = f.TipoLente ?? "Fórmula óptica",
                Detalles = f.Observaciones
            }).ToListAsync();

        return historiales
            .Concat(examenes)
            .Concat(formulas)
            .OrderByDescending(r => r.Fecha)
            .ToList();
    }
}
