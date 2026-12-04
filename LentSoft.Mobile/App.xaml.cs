using LentSoft.Mobile.Services;

namespace LentSoft.Mobile;

public partial class App : Application
{
    private readonly IAuthStorageService _storageService;
    private readonly INetworkAlertService _networkAlertService;

    public App(IAuthStorageService storageService, INetworkAlertService networkAlertService)
    {
        InitializeComponent();
        _storageService = storageService;
        _networkAlertService = networkAlertService;

        // Cargar idioma persistido
        try
        {
            string savedLang = Preferences.Default.Get("lentsoft_lang", "ES");
            LocalizationService.Instance.SetLanguage(savedLang);
        }
        catch
        {
            LocalizationService.Instance.SetLanguage("ES");
        }

        // Cargar tema persistido
        try
        {
            string savedTheme = Preferences.Default.Get("lentsoft_theme", "Light");
            UserAppTheme = savedTheme == "Dark" ? AppTheme.Dark : AppTheme.Light;
        }
        catch
        {
            UserAppTheme = AppTheme.Light;
        }
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var shell = new AppShell();
        var window = new Window(shell);

        window.Created += (s, e) =>
        {
            _networkAlertService.StartMonitoring();
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    if (await _storageService.HasValidTokenAsync())
                    {
                        await shell.GoToAsync("//main/inicio");
                    }
                }
                catch { }

                await _networkAlertService.CheckInitialConnectivityAsync();
            });
        };

        return window;
    }
}