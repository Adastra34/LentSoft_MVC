namespace LentSoft.Mobile.Services;

public interface INetworkAlertService
{
    bool HasInternet { get; }
    void StartMonitoring();
    Task CheckInitialConnectivityAsync();
    Task NotifyNoInternetOnActionAsync();
}

public class NetworkAlertService : INetworkAlertService
{
    private readonly SemaphoreSlim _alertLock = new(1, 1);
    private bool _isMonitoring;
    private DateTimeOffset _lastShownUtc = DateTimeOffset.MinValue;
    private static readonly TimeSpan ActionCooldown = TimeSpan.FromSeconds(5);

    public bool HasInternet => Connectivity.Current.NetworkAccess == NetworkAccess.Internet;

    public void StartMonitoring()
    {
        if (_isMonitoring) return;
        _isMonitoring = true;
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
    }

    public async Task CheckInitialConnectivityAsync()
    {
        if (!HasInternet)
        {
            await ShowAlertAsync(respectCooldown: false);
        }
    }

    public async Task NotifyNoInternetOnActionAsync()
    {
        if (!HasInternet)
        {
            await ShowAlertAsync(respectCooldown: true);
        }
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        if (e.NetworkAccess == NetworkAccess.Internet)
        {
            _lastShownUtc = DateTimeOffset.MinValue;
            return;
        }

        _ = ShowAlertAsync(respectCooldown: false);
    }

    private async Task ShowAlertAsync(bool respectCooldown)
    {
        if (!await _alertLock.WaitAsync(0)) return;

        try
        {
            if (respectCooldown && (DateTimeOffset.UtcNow - _lastShownUtc) < ActionCooldown)
                return;

            _lastShownUtc = DateTimeOffset.UtcNow;

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var page = Shell.Current?.CurrentPage
                           ?? (Page?)Shell.Current
                           ?? Application.Current?.Windows.FirstOrDefault()?.Page;

                if (page == null) return;

                var loc = LocalizationService.Instance;
                await page.DisplayAlert(
                    loc.GetString("NoInternet_Title"),
                    loc.GetString("NoInternet_Message"),
                    loc.GetString("Understood"));
            });
        }
        catch
        {
            // Evitar crash si la ventana aún está cerrándose o cambiando de contexto
        }
        finally
        {
            _alertLock.Release();
        }
    }
}
