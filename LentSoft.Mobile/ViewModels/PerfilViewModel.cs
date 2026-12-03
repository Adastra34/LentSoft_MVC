using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Models;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class PerfilViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly IAuthStorageService _storageService;
    private readonly IFavoriteService _favService;
    private readonly IOrderHistoryService _orderService;
    private readonly ILocalizationService _locService;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private UserDto? _user;

    [ObservableProperty]
    private string _nombreCompleto = "Usuario LentSoft";

    [ObservableProperty]
    private string _email = "usuario@lentsoft.com";

    [ObservableProperty]
    private string _initials = "LS";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isFavoritesModalVisible;

    [ObservableProperty]
    private bool _isOrdersModalVisible;

    [ObservableProperty]
    private bool _isFormulaModalVisible;

    // ── Fórmula Óptica Properties ──
    [ObservableProperty]
    private FormulaOpticaDto? _formula;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoFormula))]
    private bool _hasFormula;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoFormula))]
    private bool _isLoadingFormula;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoFormula))]
    private bool _hasFormulaError;

    [ObservableProperty]
    private string? _formulaErrorMessage;

    [ObservableProperty]
    private bool _isFormulaFromCache;

    public bool NoFormula => !HasFormula && !IsLoadingFormula && !HasFormulaError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoOrders), nameof(ShowOrdersList))]
    private bool _isLoadingOrders;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoOrders), nameof(ShowOrdersList))]
    private bool _hasOrdersError;

    [ObservableProperty]
    private string? _ordersErrorMessage;

    public bool ShowOrdersList => !IsLoadingOrders && !HasOrdersError;
    public bool NoOrders => !IsLoadingOrders && !HasOrdersError && Orders.Count == 0;

    [ObservableProperty]
    private string _currentLanguageDisplay = "ES";

    [ObservableProperty]
    private string _currentThemeDisplay = "Claro";

    // Dynamic Localized UI String Properties
    [ObservableProperty] private string _myFavoritesText = "Mis favoritos";
    [ObservableProperty] private string _myOrdersText = "Mis pedidos";
    [ObservableProperty] private string _opticPrescriptionText = "Fórmula óptica";
    [ObservableProperty] private string _myDataText = "Mis datos";
    [ObservableProperty] private string _addressesText = "Direcciones";
    [ObservableProperty] private string _languageText = "Idioma / Language";
    [ObservableProperty] private string _securityText = "Seguridad";
    [ObservableProperty] private string _notificationsText = "Notificaciones";
    [ObservableProperty] private string _logoutText = "Cerrar sesión";

    public ObservableCollection<ProductDto> Favorites { get; } = new();
    public ObservableCollection<OrderRecordDto> Orders { get; } = new();

    public PerfilViewModel(
        IApiService apiService,
        IAuthStorageService storageService,
        IFavoriteService favService,
        IOrderHistoryService orderService,
        ILocalizationService locService,
        ISessionService sessionService)
    {
        _apiService = apiService;
        _storageService = storageService;
        _favService = favService;
        _orderService = orderService;
        _locService = locService;
        _sessionService = sessionService;

        _favService.FavoritesChanged += OnFavoritesChanged;
        _locService.LanguageChanged += OnLanguageChanged;

        RefreshLanguageDisplay();
        RefreshFavorites();
    }

    private void OnFavoritesChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(RefreshFavorites);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(RefreshLanguageDisplay);
    }

    private void RefreshLanguageDisplay()
    {
        CurrentLanguageDisplay = _locService.CurrentLanguage == "ES" ? "ES" : "EN";

        MyFavoritesText = _locService.GetString("MyFavorites");
        MyOrdersText = _locService.GetString("MyOrders");
        OpticPrescriptionText = _locService.GetString("OpticPrescription");
        MyDataText = _locService.GetString("MyData");
        AddressesText = _locService.GetString("Addresses");
        LanguageText = _locService.GetString("Language");
        SecurityText = _locService.GetString("Security");
        NotificationsText = _locService.GetString("Notifications");
        LogoutText = _locService.GetString("Logout");

        if (User == null)
        {
            NombreCompleto = _locService.GetString("Perfil_DefaultUserName");
        }

        UpdateThemeDisplay();
        RefreshFavorites();

        if (Orders.Count > 0)
        {
            var currentOrders = Orders.ToList();
            Orders.Clear();
            foreach (var o in currentOrders)
            {
                Orders.Add(o);
            }
        }

        if (Formula != null)
        {
            OnPropertyChanged(nameof(Formula));
        }
    }

    private void UpdateThemeDisplay()
    {
        bool isDark = Application.Current?.UserAppTheme == AppTheme.Dark;
        if (_locService.CurrentLanguage == "EN")
        {
            CurrentThemeDisplay = isDark ? "Dark" : "Light";
        }
        else
        {
            CurrentThemeDisplay = isDark ? "Oscuro" : "Claro";
        }
    }

    public void RefreshFavorites()
    {
        Favorites.Clear();
        foreach (var p in _favService.Favorites)
        {
            Favorites.Add(p);
        }
    }

    [RelayCommand]
    public async Task LoadOrdersAsync()
    {
        if (IsLoadingOrders) return;

        try
        {
            IsLoadingOrders = true;
            HasOrdersError = false;
            OrdersErrorMessage = null;
            Orders.Clear();

            var serverOrders = await _apiService.GetOrdersAsync();
            foreach (var o in serverOrders)
            {
                Orders.Add(o);
            }
        }
        catch (ApiUnavailableException ex)
        {
            HasOrdersError = true;
            OrdersErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            HasOrdersError = true;
            OrdersErrorMessage = ex.Message;
        }
        finally
        {
            IsLoadingOrders = false;
            OnPropertyChanged(nameof(NoOrders));
        }
    }

    [RelayCommand]
    public async Task LoadProfileAsync()
    {
        try
        {
            IsBusy = true;
            RefreshFavorites();

            var cached = await _storageService.GetUserAsync();
            if (cached != null)
            {
                ApplyUser(cached);
            }

            var remote = await _apiService.GetProfileAsync();
            if (remote != null)
            {
                ApplyUser(remote);
            }

            await LoadOrdersAsync();
        }
        catch { }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyUser(UserDto u)
    {
        User = u;
        NombreCompleto = !string.IsNullOrWhiteSpace(u.NombreCompleto) ? u.NombreCompleto : $"{u.Nombre} {u.Apellido}".Trim();
        Email = u.Email;
        Initials = u.Initials;
    }

    [RelayCommand]
    private async Task MenuItemSelectedAsync(string menuItem)
    {
        switch (menuItem)
        {
            case "Mis favoritos":
                RefreshFavorites();
                IsFavoritesModalVisible = true;
                break;

            case "Mis pedidos":
                IsOrdersModalVisible = true;
                await LoadOrdersAsync();
                break;

            case "Mis datos":
                await Shell.Current.DisplayAlert(
                    _locService.GetString("Perfil_MyDataTitle"),
                    $"{_locService.GetString("Perfil_Field_Nombre")}: {NombreCompleto}\n{_locService.GetString("Perfil_Field_Email")}: {Email}\n{_locService.GetString("Perfil_Field_Telefono")}: {User?.Telefono ?? _locService.GetString("Perfil_Field_NotRegistered")}\n{_locService.GetString("Perfil_Field_Documento")}: {User?.TipoDocumento} {User?.NumeroDocumento}",
                    _locService.GetString("Accept"));
                break;

            case "Direcciones":
                await Shell.Current.DisplayAlert(
                    _locService.GetString("Perfil_AddressesTitle"),
                    $"{_locService.GetString("Perfil_AddressesDesc")}\n{User?.Direccion ?? _locService.GetString("Perfil_DefaultAddress")}",
                    _locService.GetString("Accept"));
                break;

            case "Fórmula óptica":
                await OpenFormulaModalAsync();
                break;

            case "Seguridad":
                await Shell.Current.DisplayAlert(
                    _locService.GetString("Perfil_SecurityTitle"),
                    _locService.GetString("Perfil_SecurityDesc"),
                    _locService.GetString("Accept"));
                break;

            case "Notificaciones":
                await Shell.Current.DisplayAlert(
                    _locService.GetString("Perfil_NotificationsTitle"),
                    _locService.GetString("Perfil_NotificationsDesc"),
                    _locService.GetString("Accept"));
                break;

            case "Idioma":
                ToggleLanguage();
                break;

            case "Tema":
                ToggleTheme();
                break;
        }
    }

    [RelayCommand]
    public async Task OpenFormulaModalAsync()
    {
        if (IsLoadingFormula) return; // Guard contra doble tap

        IsFormulaModalVisible = true;
        await LoadFormulaAsync();
    }

    [RelayCommand]
    public async Task RetryLoadFormulaAsync()
    {
        await LoadFormulaAsync();
    }

    private async Task LoadFormulaAsync()
    {
        try
        {
            IsLoadingFormula = true;
            HasFormulaError = false;
            FormulaErrorMessage = null;
            IsFormulaFromCache = false;

            var dto = await _apiService.GetFormulaAsync();
            if (dto.HasFormula)
            {
                Formula = dto;
                HasFormula = true;
                await _storageService.SaveFormulaAsync(dto);
            }
            else
            {
                Formula = null;
                HasFormula = false;
            }
        }
        catch (UnauthorizedAccessException)
        {
            HasFormulaError = true;
            FormulaErrorMessage = _locService.GetString("Perfil_FormulaSessionExpired");
            await _sessionService.EndSessionAsync();
        }
        catch (Exception ex)
        {
            // Intento de recuperación desde caché offline
            var cached = await _storageService.GetCachedFormulaAsync();
            if (cached != null && cached.HasFormula)
            {
                Formula = cached;
                HasFormula = true;
                IsFormulaFromCache = true;
                HasFormulaError = false;
            }
            else
            {
                HasFormula = false;
                HasFormulaError = true;
                FormulaErrorMessage = !string.IsNullOrWhiteSpace(ex.Message)
                    ? ex.Message
                    : _locService.GetString("Perfil_FormulaLoadError");
            }
        }
        finally
        {
            IsLoadingFormula = false;
        }
    }

    [RelayCommand]
    private async Task GoToAgendarCitaFromFormulaAsync()
    {
        IsFormulaModalVisible = false;
        await Shell.Current.GoToAsync("//main/citas");
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        if (Application.Current != null)
        {
            if (Application.Current.UserAppTheme == AppTheme.Dark)
            {
                Application.Current.UserAppTheme = AppTheme.Light;
            }
            else
            {
                Application.Current.UserAppTheme = AppTheme.Dark;
            }

            try
            {
                Preferences.Default.Set("lentsoft_theme", Application.Current.UserAppTheme == AppTheme.Dark ? "Dark" : "Light");
            }
            catch { }

            UpdateThemeDisplay();
        }
    }

    [RelayCommand]
    private void ToggleLanguage()
    {
        string nextLang = _locService.CurrentLanguage == "ES" ? "EN" : "ES";
        _locService.SetLanguage(nextLang);
    }

    [RelayCommand]
    private void RemoveFavorite(ProductDto product)
    {
        if (product == null) return;
        _favService.ToggleFavorite(product);
        RefreshFavorites();
    }

    [RelayCommand]
    private void CloseFavorites()
    {
        IsFavoritesModalVisible = false;
    }

    [RelayCommand]
    private void CloseOrders()
    {
        IsOrdersModalVisible = false;
    }

    [RelayCommand]
    private void CloseFormula()
    {
        IsFormulaModalVisible = false;
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        bool confirm = await Shell.Current.DisplayAlert(
            _locService.GetString("Logout"),
            _locService.GetString("Perfil_LogoutConfirm"),
            _locService.GetString("Perfil_LogoutYes"),
            _locService.GetString("Perfil_LogoutCancel"));

        if (confirm)
        {
            await _sessionService.EndSessionAsync();
        }
    }
}
