using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Models;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class InicioViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly IAuthStorageService _storageService;
    private readonly ILocalizationService _locService;

    [ObservableProperty]
    private string _userName = "Usuario";

    [ObservableProperty]
    private string _greeting = "Hola, Usuario";

    [ObservableProperty]
    private string _currentDate = string.Empty;

    [ObservableProperty]
    private AppointmentDto? _proximaCita;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoProximaCita))]
    private bool _hasProximaCita;

    [ObservableProperty]
    private InvoiceDto? _ultimaFactura;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoUltimaFactura))]
    private bool _hasUltimaFactura;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoProximaCita))]
    [NotifyPropertyChangedFor(nameof(NoUltimaFactura))]
    private bool _hasError;

    [ObservableProperty]
    private string? _errorMessage;

    public bool NoProximaCita => !HasProximaCita && !HasError;
    public bool NoUltimaFactura => !HasUltimaFactura && !HasError;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRefreshing;

    public InicioViewModel(IApiService apiService, IAuthStorageService storageService, ILocalizationService locService)
    {
        _apiService = apiService;
        _storageService = storageService;
        _locService = locService;

        _locService.LanguageChanged += OnLanguageChanged;
        UpdateLocalizedHeader();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(UpdateLocalizedHeader);
    }

    private void UpdateLocalizedHeader()
    {
        var culture = _locService.CurrentLanguage == "EN" ? new CultureInfo("en-US") : new CultureInfo("es-CO");
        if (_locService.CurrentLanguage == "EN")
        {
            CurrentDate = DateTime.Now.ToString("dddd, MMMM dd", culture);
            Greeting = string.IsNullOrWhiteSpace(UserName) || UserName == "Usuario" ? "Hello, User" : $"Hello, {UserName}";
        }
        else
        {
            CurrentDate = DateTime.Now.ToString("dddd, dd 'de' MMMM", culture);
            Greeting = string.IsNullOrWhiteSpace(UserName) || UserName == "Usuario" ? "Hola, Usuario" : $"Hola, {UserName}";
        }

        if (!string.IsNullOrEmpty(CurrentDate))
        {
            CurrentDate = char.ToUpper(CurrentDate[0]) + CurrentDate.Substring(1);
        }

        if (ProximaCita != null)
        {
            OnPropertyChanged(nameof(ProximaCita));
        }

        if (UltimaFactura != null)
        {
            OnPropertyChanged(nameof(UltimaFactura));
        }
    }

    [RelayCommand]
    public async Task LoadDataAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            HasError = false;

            var user = await _storageService.GetUserAsync();
            if (user != null)
            {
                UserName = user.Nombre;
                UpdateLocalizedHeader();
            }

            // Cargar Citas
            var appResponse = await _apiService.GetAppointmentsAsync();
            ProximaCita = appResponse.ProximaCita;
            HasProximaCita = ProximaCita != null;

            // Cargar Facturas
            var invoices = await _apiService.GetInvoicesAsync();
            UltimaFactura = invoices.FirstOrDefault();
            HasUltimaFactura = UltimaFactura != null;
        }
        catch (ApiUnavailableException ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            HasError = true;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task GoToTiendaAsync()
    {
        await Shell.Current.GoToAsync("//main/tienda");
    }

    [RelayCommand]
    private async Task GoToCitasAsync()
    {
        await Shell.Current.GoToAsync("//main/citas");
    }

    [RelayCommand]
    private async Task GoToFacturasAsync()
    {
        await Shell.Current.GoToAsync("//main/facturas");
    }
}
