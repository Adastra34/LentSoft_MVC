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

        _locService.LanguageChanged += OnLanguageChanged;

        WeakReferenceMessenger.Default.Register<AppointmentsChangedMessage>(this, (r, m) =>
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                await LoadAppointmentsAsync();
            });
        });
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (ProximaCita != null)
            {
                OnPropertyChanged(nameof(ProximaCita));
            }

            if (Historial.Count > 0)
            {
                var current = Historial.ToList();
                Historial.Clear();
                foreach (var item in current)
                {
                    Historial.Add(item);
                }
            }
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

        string confirmMsg = string.Format(
            _locService.GetString("Citas_ConfirmCancelFormat"),
            appointment.Servicio,
            appointment.DisplayFechaCortaLocalized);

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
                $"{appointment.Servicio} ({appointment.EstadoDisplay})",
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
        string details =
            $"{_locService.GetString("Citas_Detail_Date")}: {appointment.DisplayFechaHoraLocalized}\n" +
            $"{_locService.GetString("Citas_Detail_Status")}: {appointment.EstadoDisplay}\n" +
            $"{_locService.GetString("Citas_Detail_Specialist")}: {appointment.OptometraDisplay}\n" +
            $"{_locService.GetString("Citas_Detail_Notes")}: {notas}";

        await Shell.Current.DisplayAlert(
            appointment.Servicio,
            details,
            _locService.GetString("Close"));
    }
}
