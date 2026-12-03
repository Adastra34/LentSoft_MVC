using System.Globalization;
using System.Text.Json.Serialization;

namespace LentSoft.Mobile.Models;

public class AppointmentDto
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("servicio")]
    public string Servicio { get; set; } = string.Empty;

    [JsonPropertyName("fechaHora")]
    public DateTime FechaHora { get; set; }

    [JsonPropertyName("estado")]
    public string Estado { get; set; } = "Pendiente";

    [JsonPropertyName("estadoRaw")]
    public string EstadoRaw { get; set; } = "pendiente";

    [JsonPropertyName("notas")]
    public string? Notas { get; set; }

    [JsonPropertyName("optometraNombre")]
    public string OptometraNombre { get; set; } = "Optómetra de turno";

    public bool IsAsistio => EstadoRaw.Equals("completada", StringComparison.OrdinalIgnoreCase) || Estado.Equals("Asistió", StringComparison.OrdinalIgnoreCase);
    public bool IsCancelada => EstadoRaw.Equals("cancelada", StringComparison.OrdinalIgnoreCase) || Estado.Equals("Cancelada", StringComparison.OrdinalIgnoreCase);
    public bool CanManage => EstadoRaw.Equals("pendiente", StringComparison.OrdinalIgnoreCase) || EstadoRaw.Equals("confirmada", StringComparison.OrdinalIgnoreCase);

    public string BadgeBackgroundColor => IsCancelada ? "#FEE2E2" : (IsAsistio ? "#DCFCE7" : "#FEF3C7");
    public string BadgeTextColor => IsCancelada ? "#DC2626" : (IsAsistio ? "#2FBF71" : "#D97706");

    // FechaHora ya se almacena en hora local de Bogotá. Formatear directamente para evitar desfase por .ToLocalTime()
    public string DisplayFechaHora
    {
        get
        {
            var dt = FechaHora.Kind == DateTimeKind.Utc ? FechaHora.ToLocalTime() : FechaHora;
            return dt.ToString("dddd, dd MMMM yyyy - hh:mm tt", new CultureInfo("es-CO"));
        }
    }

    public string DisplayFechaCorta
    {
        get
        {
            var dt = FechaHora.Kind == DateTimeKind.Utc ? FechaHora.ToLocalTime() : FechaHora;
            return dt.ToString("dd MMM yyyy, hh:mm tt", new CultureInfo("es-CO"));
        }
    }

    public string EstadoDisplay
    {
        get
        {
            var loc = Services.LocalizationService.Instance;
            return (EstadoRaw ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pendiente" => loc.GetString("Status_Appointment_Pending"),
                "confirmada" => loc.GetString("Status_Appointment_Confirmed"),
                "completada" => loc.GetString("Status_Appointment_Completed"),
                "cancelada" => loc.GetString("Status_Appointment_Canceled"),
                "" => string.IsNullOrWhiteSpace(Estado) || Estado.Equals("Pendiente", StringComparison.OrdinalIgnoreCase)
                    ? loc.GetString("Status_Default_Pending")
                    : Estado,
                _ => !string.IsNullOrWhiteSpace(Estado) ? Estado : EstadoRaw!
            };
        }
    }

    public string OptometraDisplay =>
        string.IsNullOrWhiteSpace(OptometraNombre) || OptometraNombre.Equals("Optómetra de turno", StringComparison.OrdinalIgnoreCase)
            ? Services.LocalizationService.Instance.GetString("Appointment_DefaultOptometrist")
            : OptometraNombre;

    public string DisplayFechaHoraLocalized
    {
        get
        {
            var dt = FechaHora.Kind == DateTimeKind.Utc ? FechaHora.ToLocalTime() : FechaHora;
            var culture = Services.LocalizationService.Instance.CurrentLanguage == "EN"
                ? new CultureInfo("en-US")
                : new CultureInfo("es-CO");
            return dt.ToString("dddd, dd MMMM yyyy - hh:mm tt", culture);
        }
    }

    public string DisplayFechaCortaLocalized
    {
        get
        {
            var dt = FechaHora.Kind == DateTimeKind.Utc ? FechaHora.ToLocalTime() : FechaHora;
            var culture = Services.LocalizationService.Instance.CurrentLanguage == "EN"
                ? new CultureInfo("en-US")
                : new CultureInfo("es-CO");
            return dt.ToString("dd MMM yyyy, hh:mm tt", culture);
        }
    }
}

public class AppointmentsResponseDto
{
    [JsonPropertyName("proximaCita")]
    public AppointmentDto? ProximaCita { get; set; }

    [JsonPropertyName("historial")]
    public List<AppointmentDto> Historial { get; set; } = new();
}

public class CreateAppointmentRequestDto
{
    public string Servicio { get; set; } = string.Empty;
    public DateTime FechaHora { get; set; }
    public string? Notas { get; set; }
}
