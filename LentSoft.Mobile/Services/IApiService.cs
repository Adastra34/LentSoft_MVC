using System.Net;
using LentSoft.Mobile.Models;

namespace LentSoft.Mobile.Services;

public class CheckoutValidationException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public int? FailedProductId { get; }
    public string? FailedProductName { get; }

    public CheckoutValidationException(
        string message,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest,
        int? failedProductId = null,
        string? failedProductName = null)
        : base(message)
    {
        StatusCode = statusCode;
        FailedProductId = failedProductId;
        FailedProductName = failedProductName;
    }
}

public interface IApiService
{
    Task<AuthResultDto> LoginAsync(string email, string password);
    Task<AuthResultDto> RegisterAsync(string nombre, string apellido, string tipoDocumento, string numeroDocumento, string email, string telefono, string password);
    Task<bool> ForgotPasswordAsync(string email);
    Task<List<ProductDto>> GetProductsAsync(string? categoria = null, string? search = null);
    Task<ProductDto?> GetProductByIdAsync(int id);
    Task<List<InvoiceDto>> GetInvoicesAsync();
    Task<InvoiceDto> GetInvoiceDetailAsync(int id);
    Task<byte[]> DownloadInvoicePdfAsync(int id);
    Task<MobileCheckoutResponseDto> CheckoutAsync(MobileCheckoutRequestDto request);
    Task<List<OrderRecordDto>> GetOrdersAsync();
    Task<AppointmentsResponseDto> GetAppointmentsAsync();
    Task<AppointmentDto?> CreateAppointmentAsync(string servicio, DateTime fechaHora, string? notas);
    Task<bool> CancelAppointmentAsync(int id);
    Task<AppointmentDto?> RescheduleAppointmentAsync(int id, DateTime nuevaFechaHora);
    Task<UserDto?> GetProfileAsync();
    Task<UserDto?> UpdateProfileAsync(string nombre, string? apellido, string? telefono, string? direccion);
    Task<FormulaOpticaDto> GetFormulaAsync(CancellationToken ct = default);
    Task<string> AskChatBotAsync(string mensaje, List<ChatMessageDto>? history = null);
}
