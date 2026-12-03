using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

[QueryProperty(nameof(CitaIdStr), "citaId")]
[QueryProperty(nameof(ServicioParam), "servicio")]
public partial class AgendarCitaViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly ILocalizationService _locService;

    public ObservableCollection<string> Servicios { get; } = new()
    {
        "Examen visual completo",
        "Control de lentes",
        "Primera consulta",
        "Adaptación de lentes de contacto",
        "Ajuste y mantenimiento de lentes"
    };

    [ObservableProperty]
    private string? _citaIdStr;

    [ObservableProperty]
    private string? _servicioParam;

    [ObservableProperty]
    private int _citaId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotRescheduling))]
    private bool _isRescheduling;

    public bool IsNotRescheduling => !IsRescheduling;

    [ObservableProperty]
    private string _pageTitle = "Agendar Cita Médica";

    [ObservableProperty]
    private string _pageSubtitle = "Selecciona el servicio y fecha deseada";

    [ObservableProperty]
    private string _confirmButtonText = "Confirmar y Agendar Cita";

    [ObservableProperty]
    private string _selectedServicio = "Examen visual completo";

    [ObservableProperty]
    private DateTime _minimumDate = DateTime.Today;

    [ObservableProperty]
    private DateTime _maximumDate = DateTime.Today.AddMonths(6);

    [ObservableProperty]
    private DateTime _selectedDate;

    [ObservableProperty]
    private TimeSpan _selectedTime;

    [ObservableProperty]
    private string? _notas;

    [ObservableProperty]
    private string? _dateValidationHint;

    [ObservableProperty]
    private string _dateHintColor = "#77708A";

    [ObservableProperty]
    private string? _timeValidationHint;

    [ObservableProperty]
    private string _timeHintColor = "#77708A";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsNotBusy => !IsBusy;

    public AgendarCitaViewModel(IApiService apiService, ILocalizationService locService)
    {
        _apiService = apiService;
        _locService = locService;
        _locService.LanguageChanged += OnLanguageChanged;
        InitializeDates();
        UpdateTitles();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            UpdateTitles();
            UpdateValidationHints();
        });
    }

    private void UpdateTitles()
    {
        if (IsRescheduling && CitaId > 0)
        {
            PageTitle = _locService.GetString("Agendar_ReprogramarTitulo");
            PageSubtitle = _locService.GetString("Agendar_ReprogramarSubtitulo");
            ConfirmButtonText = _locService.GetString("Agendar_BotonReprogramar");
        }
        else
        {
            PageTitle = _locService.GetString("Agendar_Titulo");
            PageSubtitle = _locService.GetString("Agendar_Subtitulo");
            ConfirmButtonText = _locService.GetString("Agendar_Boton");
        }
    }

    private static TimeZoneInfo ObtenerZonaHorariaColombia()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
        }
        catch
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
            }
            catch
            {
                return TimeZoneInfo.CreateCustomTimeZone("ColombiaFallback", TimeSpan.FromHours(-5), "Colombia Time", "Colombia Time");
            }
        }
    }

    private static DateTime ObtenerAhoraColombia()
    {
        var col = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ObtenerZonaHorariaColombia());
        return DateTime.SpecifyKind(col, DateTimeKind.Unspecified);
    }

    private void InitializeDates()
    {
        var now = ObtenerAhoraColombia();
        MinimumDate = now.Date;
        MaximumDate = now.Date.AddMonths(6);

        // Si hoy es domingo o ya pasaron las 5:00 PM, pasar al siguiente día hábil
        if (now.DayOfWeek == DayOfWeek.Sunday || now.Hour >= 17)
        {
            var next = now.Date.AddDays(1);
            while (next.DayOfWeek == DayOfWeek.Sunday)
            {
                next = next.AddDays(1);
            }
            SelectedDate = next;
            SelectedTime = new TimeSpan(10, 0, 0); // 10:00 AM
        }
        else
        {
            SelectedDate = now.Date;
            int nextHour = Math.Max(8, now.Hour + 1);
            if (nextHour >= 18) nextHour = 17;
            SelectedTime = new TimeSpan(nextHour, 0, 0);
        }

        UpdateValidationHints();
    }

    partial void OnSelectedDateChanged(DateTime value)
    {
        UpdateValidationHints();
    }

    partial void OnSelectedTimeChanged(TimeSpan value)
    {
        UpdateValidationHints();
    }

    private void UpdateValidationHints()
    {
        var now = ObtenerAhoraColombia();
        var culture = _locService.CurrentLanguage == "EN" ? new CultureInfo("en-US") : new CultureInfo("es-CO");

        // Validación de Fecha
        if (SelectedDate.Date < now.Date)
        {
            DateValidationHint = _locService.GetString("Agendar_Hint_PastDate");
            DateHintColor = "#DC2626";
        }
        else if (SelectedDate.DayOfWeek == DayOfWeek.Sunday)
        {
            DateValidationHint = _locService.GetString("Agendar_Hint_Sunday");
            DateHintColor = "#DC2626";
        }
        else if (SelectedDate.Date == now.Date && now.Hour >= 17)
        {
            DateValidationHint = _locService.GetString("Agendar_Hint_ClosedToday");
            DateHintColor = "#DC2626";
        }
        else if (SelectedDate.Date == now.Date)
        {
            DateValidationHint = string.Format(_locService.GetString("Agendar_Hint_TodayAfter"), now.ToString("hh:mm tt", culture));
            DateHintColor = "#D97706";
        }
        else
        {
            DateValidationHint = SelectedDate.ToString("dddd, dd MMMM yyyy", culture);
            DateHintColor = "#2FBF71";
        }

        // Validación de Hora (8:00 a.m. a 6:00 p.m., cita dura 60 min -> última cita a las 5:00 p.m.)
        if (SelectedTime < TimeSpan.FromHours(8) || SelectedTime + TimeSpan.FromMinutes(60) > TimeSpan.FromHours(18))
        {
            TimeValidationHint = _locService.GetString("Agendar_Hint_OutOfHours");
            TimeHintColor = "#DC2626";
        }
        else if (SelectedDate.Date == now.Date && SelectedTime <= now.TimeOfDay)
        {
            TimeValidationHint = string.Format(_locService.GetString("Agendar_Hint_PastTime"), now.ToString("hh:mm tt", culture));
            TimeHintColor = "#DC2626";
        }
        else
        {
            TimeValidationHint = _locService.GetString("Agendar_Hint_TimeAvailable");
            TimeHintColor = "#2FBF71";
        }
    }

    partial void OnCitaIdStrChanged(string? value)
    {
        if (int.TryParse(value, out int id) && id > 0)
        {
            CitaId = id;
            IsRescheduling = true;
        }
        else
        {
            CitaId = 0;
            IsRescheduling = false;
        }
        UpdateTitles();
        UpdateValidationHints();
    }

    partial void OnServicioParamChanged(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            SelectedServicio = Uri.UnescapeDataString(value);
        }
    }

    [RelayCommand]
    private async Task ConfirmarCitaAsync()
    {
        if (IsBusy) return;

        ErrorMessage = null;
        var now = ObtenerAhoraColombia();

        // 1. Validar servicio
        if (string.IsNullOrWhiteSpace(SelectedServicio))
        {
            ErrorMessage = _locService.GetString("Agendar_Val_ServicioRequerido");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_Validacion"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 2. Validar que la fecha no sea anterior a hoy (Colombia)
        if (SelectedDate.Date < now.Date)
        {
            ErrorMessage = _locService.GetString("Agendar_Val_FechaPasada");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_FechaNoValida"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 3. Validar domingo
        if (SelectedDate.DayOfWeek == DayOfWeek.Sunday)
        {
            ErrorMessage = _locService.GetString("Agendar_Val_Domingo");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_DiaNoHabil"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 4. Validar si hoy ya cerró
        if (SelectedDate.Date == now.Date && now.Hour >= 17)
        {
            ErrorMessage = _locService.GetString("Agendar_Val_CerradoHoy");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_ClinicaCerrada"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 5. Validar horario de atención (8:00 a.m. a 6:00 p.m., cita dura 60 min -> fin <= 18:00)
        if (SelectedTime < TimeSpan.FromHours(8) || SelectedTime + TimeSpan.FromMinutes(60) > TimeSpan.FromHours(18))
        {
            ErrorMessage = _locService.GetString("Agendar_Val_FueraDeHorario");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_HorarioNoPermitido"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 6. Validar que si es hoy, la hora sea estrictamente posterior a la hora actual y enviar sin conversión a UTC
        var fechaHora = DateTime.SpecifyKind(SelectedDate.Date + SelectedTime, DateTimeKind.Unspecified);
        if (fechaHora <= now)
        {
            ErrorMessage = string.Format(_locService.GetString("Agendar_Val_HoraPasada"), $"{SelectedTime:hh\\:mm}", $"{now:hh:mm tt}");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_HoraNoValida"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        // 7. Validar longitud de notas
        if (!string.IsNullOrWhiteSpace(Notas) && Notas.Length > 500)
        {
            ErrorMessage = _locService.GetString("Agendar_Val_NotasMax");
            await Shell.Current.DisplayAlert(_locService.GetString("Agendar_Val_Notas"), ErrorMessage, _locService.GetString("Understood"));
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            if (IsRescheduling && CitaId > 0)
            {
                var result = await _apiService.RescheduleAppointmentAsync(CitaId, fechaHora);

                string successMsg = _locService.CurrentLanguage == "EN"
                    ? $"Your appointment has been successfully rescheduled for {fechaHora:MM/dd/yyyy hh:mm tt}."
                    : $"Tu cita ha sido reprogramada exitosamente para el {fechaHora:dd/MM/yyyy hh:mm tt}.";

                await Shell.Current.DisplayAlert(
                    _locService.GetString("Agendar_ReprogramadaTitulo"),
                    successMsg,
                    _locService.GetString("Accept"));
            }
            else
            {
                var result = await _apiService.CreateAppointmentAsync(SelectedServicio, fechaHora, Notas);

                string successMsg = _locService.CurrentLanguage == "EN"
                    ? $"Your appointment for {SelectedServicio} was successfully scheduled for {fechaHora:MM/dd/yyyy hh:mm tt}."
                    : $"Tu cita para {SelectedServicio} fue programada exitosamente para el {fechaHora:dd/MM/yyyy hh:mm tt}.";

                await Shell.Current.DisplayAlert(
                    _locService.GetString("Agendar_ExitoTitulo"),
                    successMsg,
                    _locService.GetString("Accept"));
            }

            CitaIdStr = null;
            CitaId = 0;
            IsRescheduling = false;

            WeakReferenceMessenger.Default.Send(new AppointmentsChangedMessage());
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            await Shell.Current.DisplayAlert(
                _locService.GetString("Error"),
                ex.Message,
                _locService.GetString("Accept"));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelarAsync()
    {
        CitaIdStr = null;
        CitaId = 0;
        IsRescheduling = false;
        await Shell.Current.GoToAsync("..");
    }
}
