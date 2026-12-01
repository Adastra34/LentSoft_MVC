using LentSoft.Web.Models.Entities;

namespace LentSoft.Web.Services;

public class CheckoutConfirmRequest
{
    public string? NumeroTarjeta { get; set; }
    public string? NombreTarjeta { get; set; }
    public string? Expiracion { get; set; }
    public string? Cvv { get; set; }
    public string DireccionEnvio { get; set; } = string.Empty;
}

public enum CheckoutStatus
{
    Success,
    EmptyCart,
    OutOfStock,
    PaymentFailed,
    DuplicateOrConflict,
    Error
}

public class CheckoutConfirmResult
{
    public CheckoutStatus Status { get; set; }
    public bool Success => Status == CheckoutStatus.Success;
    public string Message { get; set; } = string.Empty;
    public Order? Order { get; set; }
    public int? FailedProductId { get; set; }
    public string? FailedProductName { get; set; }
}

public interface ICheckoutService
{
    Task<CheckoutConfirmResult> ConfirmarCompraAsync(int userId, CheckoutConfirmRequest request, Cart? fallbackCart = null);
}
