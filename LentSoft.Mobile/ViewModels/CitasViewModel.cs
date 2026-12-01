using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using LentSoft.Mobile.Models;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public sealed record AppointmentsChangedMessage;

public partial class CitasViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly ILocalizationService _locService;

    [ObservableProperty]
    private AppointmentDto? _proximaCita;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoProximaCita))]
    private bool _hasProximaCita;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoHistorial))]
    private bool _hasHistorial;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoProximaCita))]
    [NotifyPropertyChangedFor(nameof(NoHistorial))]
    private bool _hasError;

    [ObservableProperty]
    private string? _errorMessage;

    public bool NoProximaCita => !HasProximaCita && !HasError;
    public bool NoHistorial => !HasHistorial && !HasError;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRefreshing;

    public ObservableCollection<AppointmentDto> Historial { get; } = new();

    public CitasViewModel(IApiService apiService, ILocalizationService locService)
    {
        _apiService = apiService;
        _locService = locService;

        WeakReferenceMessenger.Default.Register<AppointmentsChangedMessage>(this, (r, m) =>
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await LoadAppointmentsAsync();
            });
        });
    }

    [RelayCommand]
    public async Task LoadAppointmentsAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            HasError = false;
            ProximaCita = null;
            HasProximaCita = false;
            HasHistorial = false;
            Historial.Clear();

            var response = await _apiService.GetAppointmentsAsync();
            ProximaCita = response.ProximaCita;
            HasProximaCita = ProximaCita != null;

            foreach (var cita in response.Historial)
            {
                Historial.Add(cita);
            }

            HasHistorial = Historial.Count > 0;
        }
        catch (ApiUnavailableException ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
            HasProximaCita = false;
            HasHistorial = false;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
            HasProximaCita = false;
            HasHistorial = false;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenAgendarModalAsync()
    {
        await Shell.Current.GoToAsync("agendar_cita");
    }

    [RelayCommand]
    private async Task ReprogramarProximaCitaAsync()
    {
        if (ProximaCita != null)
        {
            await ReprogramarCitaAsync(ProximaCita);
        }
    }

    [RelayCommand]
    private async Task CancelarProximaCitaAsync()
    {
        if (ProximaCita != null)
        {
            await CancelarCitaAsync(ProximaCita);
        }
    }

    [RelayCommand]
    public async Task ReprogramarCitaAsync(AppointmentDto? appointment)
    {
        if (appointment == null) return;

        if (!appointment.CanManage)
        {
            await Shell.Current.DisplayAlert(_locService.GetString("Aviso"), _locService.GetString("Citas_NoModificable"), _locService.GetString("Accept"));
            return;
        }

        await Shell.Current.GoToAsync($"agendar_cita?citaId={appointment.Id}&servicio={Uri.EscapeDataString(appointment.Servicio)}");
    }

    [RelayCommand]
    public async Task CancelarCitaAsync(AppointmentDto? appointment)
    {
        if (appointment == null) return;

        if (!appointment.CanManage)
        {
            await Shell.Current.DisplayAlert(_locService.GetString("Aviso"), _locService.GetString("Citas_NoCancelable"), _locService.GetString("Accept"));
            return;
        }

        string confirmMsg = _locService.CurrentLanguage == "EN"
            ? $"Are you sure you want to cancel your \"{appointment.Servicio}\" appointment scheduled for {appointment.DisplayFechaCorta}?"
            : $"¿Estás seguro de que deseas cancelar tu cita de \"{appointment.Servicio}\" programada para el {appointment.DisplayFechaCorta}?";

        bool confirm = await Shell.Current.DisplayAlert(
            _locService.GetString("Citas_Cancelar"),
            confirmMsg,
            _locService.GetString("Citas_SiCancelar"),
            _locService.GetString("Citas_No"));

        if (!confirm) return;

        try
        {
            IsBusy = true;
            await _apiService.CancelAppointmentAsync(appointment.Id);

            await Shell.Current.DisplayAlert(
                _locService.GetString("Citas_Cancelar"),
                _locService.GetString("Citas_CanceladaExito"),
                _locService.GetString("Accept"));

            await LoadAppointmentsAsync();
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert(
                _locService.GetString("Error"),
                $"{_locService.GetString("Citas_ErrorCancelar")}: {ex.Message}",
                _locService.GetString("Accept"));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AppointmentSelectedAsync(AppointmentDto? appointment)
    {
        if (appointment == null) return;

        if (appointment.CanManage)
        {
            string action = await Shell.Current.DisplayActionSheet(
                $"{appointment.Servicio} ({appointment.Estado})",
                _locService.GetString("Close"),
                null,
                _locService.GetString("Citas_Reprogramar"),
                _locService.GetString("Citas_Cancelar"),
                _locService.GetString("Citas_VerDetalles"));

            if (action == _locService.GetString("Citas_Reprogramar") || action == "Reprogramar cita")
            {
                await ReprogramarCitaAsync(appointment);
            }
            else if (action == _locService.GetString("Citas_Cancelar") || action == "Cancelar cita")
            {
                await CancelarCitaAsync(appointment);
            }
            else if (action == _locService.GetString("Citas_VerDetalles") || action == "Ver detalles")
            {
                await MostrarDetallesAsync(appointment);
            }
        }
        else
        {
            await MostrarDetallesAsync(appointment);
        }
    }

    private async Task MostrarDetallesAsync(AppointmentDto appointment)
    {
        string notas = appointment.Notas ?? _locService.GetString("Citas_Ninguna");
        string details = _locService.CurrentLanguage == "EN"
            ? $"Date: {appointment.DisplayFechaHora}\nStatus: {appointment.Estado}\nSpecialist: {appointment.OptometraNombre}\nNotes: {notas}"
            : $"Fecha: {appointment.DisplayFechaHora}\nEstado: {appointment.Estado}\nEspecialista: {appointment.OptometraNombre}\nNotas: {notas}";

        await Shell.Current.DisplayAlert(
            appointment.Servicio,
            details,
            _locService.GetString("Close"));
    }
}
