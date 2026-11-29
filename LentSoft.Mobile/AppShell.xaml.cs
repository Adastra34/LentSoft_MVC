using LentSoft.Mobile.Services;
using LentSoft.Mobile.Views;

namespace LentSoft.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute("register", typeof(RegisterPage));
        Routing.RegisterRoute("agendar_cita", typeof(AgendarCitaModal));

        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        UpdateTabTitles();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(UpdateTabTitles);
    }

    private void UpdateTabTitles()
    {
        var loc = LocalizationService.Instance;
        if (TabInicio != null) TabInicio.Title = loc["Tab_Inicio"];
        if (TabTienda != null) TabTienda.Title = loc["Tab_Tienda"];
        if (TabFacturas != null) TabFacturas.Title = loc["Tab_Facturas"];
        if (TabCitas != null) TabCitas.Title = loc["Tab_Citas"];
        if (TabPerfil != null) TabPerfil.Title = loc["Tab_Perfil"];
    }
}
