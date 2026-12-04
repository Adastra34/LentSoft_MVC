using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LentSoft.Mobile.Models;

namespace LentSoft.Mobile.Services;

public class ApiService : IApiService
{
    private readonly HttpClient _httpClient;
    private readonly IAuthStorageService _storageService;

    public ApiService(HttpClient httpClient, IAuthStorageService storageService)
    {
        _httpClient = httpClient;
        _storageService = storageService;
    }

    public async Task<AuthResultDto> LoginAsync(string email, string password)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.Login, new
            {
                email = email.Trim(),
                password
            });

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                string errorMsg = LocalizationService.Instance.GetString("Login_Error");
                try
                {
                    using var doc = JsonDocument.Parse(errorContent);
                    if (doc.RootElement.TryGetProperty("message", out var msgProp))
                        errorMsg = msgProp.GetString() ?? errorMsg;
                }
                catch { }

                return new AuthResultDto { Message = errorMsg };
            }

            var result = await response.Content.ReadFromJsonAsync<AuthResultDto>();
            if (result != null && !string.IsNullOrWhiteSpace(result.Token))
            {
                await _storageService.SaveTokenAsync(result.Token);
                if (result.User != null)
                {
                    await _storageService.SaveUserAsync(result.User);
                }
            }

            return result ?? new AuthResultDto { Message = LocalizationService.Instance.GetString("Error_Generic") };
        }
        catch (Exception)
        {
            return new AuthResultDto { Message = LocalizationService.Instance.GetString("Error_NoConnection") };
        }
    }

    public async Task<AuthResultDto> RegisterAsync(
        string nombre, 
        string apellido, 
        string tipoDocumento, 
        string numeroDocumento, 
        string email, 
        string telefono, 
        string password)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.Register, new
            {
                nombre = nombre.Trim(),
                apellido = apellido.Trim(),
                tipoDocumento = tipoDocumento.Trim(),
                numeroDocumento = numeroDocumento.Trim(),
                email = email.Trim().ToLower(),
                telefono = telefono.Trim(),
                password
            });

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                string errorMsg = LocalizationService.Instance.GetString("Register_Error");
                try
                {
                    using var doc = JsonDocument.Parse(errorContent);
                    if (doc.RootElement.TryGetProperty("message", out var msgProp))
                        errorMsg = msgProp.GetString() ?? errorMsg;
                }
                catch { }

                return new AuthResultDto { Message = errorMsg };
            }

            var result = await response.Content.ReadFromJsonAsync<AuthResultDto>();
            if (result != null && !string.IsNullOrWhiteSpace(result.Token))
            {
                await _storageService.SaveTokenAsync(result.Token);
                if (result.User != null)
                {
                    await _storageService.SaveUserAsync(result.User);
                }
            }

            return result ?? new AuthResultDto { Message = LocalizationService.Instance.GetString("Error_Generic") };
        }
        catch (Exception)
        {
            return new AuthResultDto { Message = LocalizationService.Instance.GetString("Error_NoConnection") };
        }
    }

    public async Task<bool> ForgotPasswordAsync(string email)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.ForgotPassword, new { email = email.Trim() });
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<string?> TryExtractMessageAsync(HttpResponseMessage response)
    {
        try
        {
            var content = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(content))
            {
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("message", out var msgProp))
                {
                    var msg = msgProp.GetString();
                    if (!string.IsNullOrWhiteSpace(msg)) return msg;
                }
            }
        }
        catch { }
        return null;
    }

    public async Task<List<ProductDto>> GetProductsAsync(string? categoria = null, string? search = null)
    {
        try
        {
            var url = ApiEndpoints.Products;
            var queryParams = new List<string>();
            if (!string.IsNullOrWhiteSpace(categoria) && !categoria.Equals("todos", StringComparison.OrdinalIgnoreCase))
            {
                queryParams.Add($"categoria={Uri.EscapeDataString(categoria)}");
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                queryParams.Add($"search={Uri.EscapeDataString(search)}");
            }

            if (queryParams.Any())
            {
                url += "?" + string.Join("&", queryParams);
            }

            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_LoadProducts");
                throw new ApiUnavailableException(msg);
            }

            var products = await response.Content.ReadFromJsonAsync<List<ProductDto>>();
            return products ?? throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadProductsData"));
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_InvalidProductsResponse"), ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_ConnectionProducts"), ex);
        }
    }

    public async Task<ProductDto?> GetProductByIdAsync(int id)
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<ProductDto>($"{ApiEndpoints.Products}/{id}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<InvoiceDto>> GetInvoicesAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync(ApiEndpoints.Invoices);
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_LoadInvoices");
                throw new ApiUnavailableException(msg);
            }

            var invoices = await response.Content.ReadFromJsonAsync<List<InvoiceDto>>();
            return invoices ?? throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadInvoicesData"));
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_InvalidInvoicesResponse"), ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_ConnectionInvoices"), ex);
        }
    }

    public async Task<InvoiceDto> GetInvoiceDetailAsync(int id)
    {
        try
        {
            var response = await _httpClient.GetAsync(ApiEndpoints.InvoiceDetail(id));
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_LoadInvoiceDetail");
                throw new ApiUnavailableException(msg);
            }

            var detail = await response.Content.ReadFromJsonAsync<InvoiceDto>();
            return detail ?? throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadInvoiceDetail"));
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_InvalidInvoicesResponse"), ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_ConnectionInvoices"), ex);
        }
    }

    public async Task<byte[]> DownloadInvoicePdfAsync(int id)
    {
        try
        {
            var response = await _httpClient.GetAsync(ApiEndpoints.InvoicePdf(id));
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_DownloadInvoicePdf");
                throw new ApiUnavailableException(msg);
            }

            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (bytes == null || bytes.Length == 0)
            {
                throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_DownloadInvoicePdf"));
            }

            return bytes;
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_DownloadInvoicePdf"), ex);
        }
    }

    public async Task<MobileCheckoutResponseDto> CheckoutAsync(MobileCheckoutRequestDto request)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.Checkout, request);
            if (!response.IsSuccessStatusCode)
            {
                var rawContent = await response.Content.ReadAsStringAsync();
                string? msg = null;
                int? failedProductId = null;
                string? failedProductName = null;

                if (!string.IsNullOrWhiteSpace(rawContent))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(rawContent);
                        if (doc.RootElement.TryGetProperty("message", out var msgProp))
                        {
                            msg = msgProp.GetString();
                        }
                        if (doc.RootElement.TryGetProperty("failedProductId", out var pidProp) && pidProp.TryGetInt32(out var pid))
                        {
                            failedProductId = pid;
                        }
                        if (doc.RootElement.TryGetProperty("nombre", out var nameProp))
                        {
                            failedProductName = nameProp.GetString();
                        }
                    }
                    catch { }
                }

                if ((int)response.StatusCode >= 500)
                {
                    throw new ApiUnavailableException(msg ?? LocalizationService.Instance.GetString("Error_Generic"));
                }

                throw new CheckoutValidationException(
                    msg ?? LocalizationService.Instance.GetString("Api_Error_Checkout"),
                    response.StatusCode,
                    failedProductId,
                    failedProductName);
            }

            var result = await response.Content.ReadFromJsonAsync<MobileCheckoutResponseDto>();
            return result ?? throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Generic"));
        }
        catch (CheckoutValidationException)
        {
            throw;
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Timeout"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
    }

    public async Task<List<OrderRecordDto>> GetOrdersAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync(ApiEndpoints.Orders);
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_LoadOrders");
                throw new ApiUnavailableException(msg);
            }

            var orders = await response.Content.ReadFromJsonAsync<List<OrderApiDto>>();
            if (orders == null)
            {
                throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadOrders"));
            }

            return orders.Select(o => o.ToRecordDto()).ToList();
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Timeout"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadOrders"), ex);
        }
    }

    public async Task<AppointmentsResponseDto> GetAppointmentsAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync(ApiEndpoints.Appointments);
            if (!response.IsSuccessStatusCode)
            {
                string msg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_LoadAppointments");
                throw new ApiUnavailableException(msg);
            }

            var appointments = await response.Content.ReadFromJsonAsync<AppointmentsResponseDto>();
            return appointments ?? throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_LoadAppointmentsData"));
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (JsonException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_InvalidAppointmentsResponse"), ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"), ex);
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Api_Error_ConnectionAppointments"), ex);
        }
    }

    public async Task<AppointmentDto?> CreateAppointmentAsync(string servicio, DateTime fechaHora, string? notas)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.Appointments, new
            {
                servicio = servicio.Trim(),
                fechaHora,
                notas = notas?.Trim()
            });

            if (!response.IsSuccessStatusCode)
            {
                string errorMsg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_CreateAppointment");
                throw new ApiUnavailableException(errorMsg);
            }

            return await response.Content.ReadFromJsonAsync<AppointmentDto>();
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"));
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Generic"), ex);
        }
    }

    public async Task<bool> CancelAppointmentAsync(int id)
    {
        try
        {
            var response = await _httpClient.PutAsync($"{ApiEndpoints.Appointments}/{id}/cancel", null);
            if (!response.IsSuccessStatusCode)
            {
                string errorMsg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_CancelAppointment");
                throw new ApiUnavailableException(errorMsg);
            }

            return true;
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"));
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Generic"), ex);
        }
    }

    public async Task<AppointmentDto?> RescheduleAppointmentAsync(int id, DateTime nuevaFechaHora)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"{ApiEndpoints.Appointments}/{id}/reschedule", new
            {
                nuevaFechaHora
            });

            if (!response.IsSuccessStatusCode)
            {
                string errorMsg = await TryExtractMessageAsync(response) ?? LocalizationService.Instance.GetString("Api_Error_RescheduleAppointment");
                throw new ApiUnavailableException(errorMsg);
            }

            return await response.Content.ReadFromJsonAsync<AppointmentDto>();
        }
        catch (ApiUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_NoConnection"));
        }
        catch (Exception ex)
        {
            throw new ApiUnavailableException(LocalizationService.Instance.GetString("Error_Generic"), ex);
        }
    }

    public async Task<UserDto?> GetProfileAsync()
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<UserDto>(ApiEndpoints.Profile);
        }
        catch
        {
            return await _storageService.GetUserAsync();
        }
    }

    public async Task<UserDto?> UpdateProfileAsync(string nombre, string? apellido, string? telefono, string? direccion)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync(ApiEndpoints.Profile, new
            {
                nombre = nombre.Trim(),
                apellido = apellido?.Trim(),
                telefono = telefono?.Trim(),
                direccion = direccion?.Trim()
            });

            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<UserDto>();
                if (user != null)
                {
                    await _storageService.SaveUserAsync(user);
                    return user;
                }
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    public async Task<FormulaOpticaDto> GetFormulaAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(ApiEndpoints.Formula, ct);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new UnauthorizedAccessException(LocalizationService.Instance.GetString("Api_Error_Unauthorized"));
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync(ct);
            string errorMsg = LocalizationService.Instance.GetString("Api_Error_LoadFormula");
            try
            {
                using var doc = JsonDocument.Parse(errorContent);
                if (doc.RootElement.TryGetProperty("message", out var msgProp))
                {
                    var parsed = msgProp.GetString();
                    if (!string.IsNullOrWhiteSpace(parsed)) errorMsg = parsed;
                }
            }
            catch { }

            throw new InvalidOperationException(errorMsg);
        }

        var formula = await response.Content.ReadFromJsonAsync<FormulaOpticaDto>(cancellationToken: ct);
        return formula ?? new FormulaOpticaDto { HasFormula = false, Message = LocalizationService.Instance.GetString("Perfil_NoFormulaTitle") };
    }

    public async Task<string> AskChatBotAsync(string mensaje, List<ChatMessageDto>? history = null)
    {
        if (string.IsNullOrWhiteSpace(mensaje)) return LocalizationService.Instance.GetString("Chat_EmptyPrompt");

        string userText = mensaje.Trim();

        try
        {
            var apiHistory = history?
                .TakeLast(6)
                .Select(m => new { role = m.IsUser ? "user" : "assistant", content = m.Message })
                .ToList() ?? new();

            var response = await _httpClient.PostAsJsonAsync(ApiEndpoints.Chat, new
            {
                mensaje = userText,
                historial = apiHistory
            });

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return LocalizationService.Instance.GetString("Chat_RateLimit");
            }

            if (response.StatusCode == HttpStatusCode.ServiceUnavailable || response.StatusCode == HttpStatusCode.GatewayTimeout)
            {
                var errMsg = await TryExtractMessageAsync(response);
                return string.IsNullOrWhiteSpace(errMsg)
                    ? LocalizationService.Instance.GetString("Chat_ErrConexion")
                    : errMsg;
            }

            if (response.IsSuccessStatusCode)
            {
                using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
                if (doc.RootElement.TryGetProperty("respuesta", out var respProp))
                {
                    var txt = respProp.GetString();
                    if (!string.IsNullOrWhiteSpace(txt)) return txt;
                }
            }

            return LocalizationService.Instance.GetString("Chat_ErrProcesar");
        }
        catch (HttpRequestException)
        {
            return LocalizationService.Instance.GetString("Chat_ErrConexion");
        }
        catch (Exception)
        {
            return LocalizationService.Instance.GetString("Chat_ErrGeneral");
        }
    }
}
