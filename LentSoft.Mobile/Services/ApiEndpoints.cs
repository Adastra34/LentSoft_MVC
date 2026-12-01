namespace LentSoft.Mobile.Services;

public static class ApiEndpoints
{
    public const string Login = "api/auth/login";
    public const string Register = "api/auth/register";
    public const string ForgotPassword = "api/auth/forgot-password";
    public const string Products = "api/products";
    public const string Invoices = "api/invoices";
    public const string Orders = "api/orders";
    public const string Checkout = "api/mobile/checkout";
    public const string Appointments = "api/appointments";
    public const string Profile = "api/users/me";
    public const string Formula = "api/users/me/formula";
    public const string Chat = "Chat/Ask";

    public static string InvoiceDetail(int id) => $"api/invoices/{id}/detalle";
    public static string InvoicePdf(int id) => $"api/invoices/{id}/pdf";
}
