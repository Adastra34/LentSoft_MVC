using Microsoft.Extensions.Logging;
using LentSoft.Mobile.Services;
using LentSoft.Mobile.ViewModels;
using LentSoft.Mobile.Views;

namespace LentSoft.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // ── Unhandled Exception Traps ──
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"[CRITICAL UNHANDLED EXCEPTION] {e.ExceptionObject}");
        };
        TaskScheduler.UnobservedTaskException += (s, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"[UNOBSERVED TASK EXCEPTION] {e.Exception}");
            e.SetObserved();
        };

        // ── Client Services ──
        builder.Services.AddSingleton<IAuthStorageService, AuthStorageService>();
        builder.Services.AddSingleton<ICartService, CartService>();
        builder.Services.AddSingleton<ILocalizationService, LocalizationService>();
        builder.Services.AddSingleton<IFavoriteService, FavoriteService>();
        builder.Services.AddSingleton<IOrderHistoryService, OrderHistoryService>();
        builder.Services.AddSingleton<IInvoiceService, InvoiceService>();
        builder.Services.AddSingleton<ISessionService, SessionService>();
        builder.Services.AddTransient<AuthenticatedHttpClientHandler>();

        string baseUrl;
        if (DeviceInfo.Platform == DevicePlatform.Android)
        {
            baseUrl = (DeviceInfo.DeviceType == DeviceType.Virtual)
                ? "http://10.0.2.2:5000/"
                : "https://lentsoft.dpdns.org/";
        }
        else
        {
            baseUrl = "http://localhost:5000/";
        }

        var httpClientBuilder = builder.Services.AddHttpClient<IApiService, ApiService>(client =>
        {
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(15);
        })
        .AddHttpMessageHandler<AuthenticatedHttpClientHandler>();

#if ANDROID
        httpClientBuilder.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true
        });
#endif

        // ── ViewModels ──
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<RegisterViewModel>();
        builder.Services.AddTransient<InicioViewModel>();
        builder.Services.AddTransient<TiendaViewModel>();
        builder.Services.AddTransient<FacturasViewModel>();
        builder.Services.AddTransient<CitasViewModel>();
        builder.Services.AddTransient<AgendarCitaViewModel>();
        builder.Services.AddTransient<PerfilViewModel>();

        // ── Views ──
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<RegisterPage>();
        builder.Services.AddTransient<InicioPage>();
        builder.Services.AddTransient<TiendaPage>();
        builder.Services.AddTransient<FacturasPage>();
        builder.Services.AddTransient<CitasPage>();
        builder.Services.AddTransient<AgendarCitaModal>();
        builder.Services.AddTransient<PerfilPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
