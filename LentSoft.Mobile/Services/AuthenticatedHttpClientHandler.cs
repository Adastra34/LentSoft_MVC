using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace LentSoft.Mobile.Services;

public class AuthenticatedHttpClientHandler : DelegatingHandler
{
    private readonly IAuthStorageService _storageService;
    private readonly IServiceProvider _serviceProvider;

    public AuthenticatedHttpClientHandler(IAuthStorageService storageService, IServiceProvider serviceProvider)
    {
        _storageService = storageService;
        _serviceProvider = serviceProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _storageService.GetTokenAsync();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            if (ex is TaskCanceledException { InnerException: TimeoutException })
            {
                string timeoutMsg = LocalizationService.Instance.GetString("Error_Timeout");
                return new HttpResponseMessage(HttpStatusCode.GatewayTimeout)
                {
                    Content = new StringContent(JsonSerializer.Serialize(new { message = timeoutMsg }), System.Text.Encoding.UTF8, "application/json")
                };
            }

            throw;
        }
        catch (HttpRequestException)
        {
            string noConnMsg = LocalizationService.Instance.GetString("Error_NoConnection");
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { message = noConnMsg }), System.Text.Encoding.UTF8, "application/json")
            };
        }
        catch (Exception)
        {
            string noConnMsg = LocalizationService.Instance.GetString("Error_NoConnection");
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { message = noConnMsg }), System.Text.Encoding.UTF8, "application/json")
            };
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            // Disparar cierre de sesión centralizado
            _ = Task.Run(async () =>
            {
                try
                {
                    var sessionService = _serviceProvider.GetService<ISessionService>();
                    if (sessionService != null)
                    {
                        await sessionService.EndSessionAsync();
                    }
                    else
                    {
                        await _storageService.ClearAsync();
                        await MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            if (Shell.Current != null)
                            {
                                await Shell.Current.GoToAsync("//login");
                            }
                        });
                    }
                }
                catch { }
            });
        }

        return response;
    }
}
