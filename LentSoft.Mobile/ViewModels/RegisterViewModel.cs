using System.Net.Mail;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class RegisterViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly ILocalizationService _locService;

    [ObservableProperty]
    private string _nombre = string.Empty;

    [ObservableProperty]
    private string _apellido = string.Empty;

    [ObservableProperty]
    private string _tipoDocumento = "CC";

    [ObservableProperty]
    private string _numeroDocumento = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _telefono = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsNotBusy => !IsBusy;

    public RegisterViewModel(IApiService apiService, ILocalizationService locService)
    {
        _apiService = apiService;
        _locService = locService;
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(Apellido) ||
            string.IsNullOrWhiteSpace(NumeroDocumento) || string.IsNullOrWhiteSpace(Email) ||
            string.IsNullOrWhiteSpace(Telefono) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = _locService.GetString("Register_AllFieldsRequired");
            return;
        }

        // Validación de formato de correo
        if (!IsValidEmail(Email.Trim()))
        {
            ErrorMessage = _locService.GetString("Register_InvalidEmail");
            return;
        }

        // Validación de teléfono (mínimo 7 dígitos, numérico)
        var cleanPhone = Regex.Replace(Telefono.Trim(), @"[^\d]", "");
        if (cleanPhone.Length < 7 || cleanPhone.Length > 15)
        {
            ErrorMessage = _locService.GetString("Register_InvalidPhone");
            return;
        }

        // Validación de longitud mínima de contraseña
        if (Password.Length < 6)
        {
            ErrorMessage = _locService.GetString("Register_PasswordMinLength");
            return;
        }

        if (Password != ConfirmPassword)
        {
            ErrorMessage = _locService.GetString("Register_PasswordMismatch");
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var result = await _apiService.RegisterAsync(
                Nombre.Trim(),
                Apellido.Trim(),
                TipoDocumento.Trim(),
                NumeroDocumento.Trim(),
                Email.Trim(),
                cleanPhone,
                Password);

            if (!string.IsNullOrWhiteSpace(result.Token))
            {
                await Shell.Current.GoToAsync("//main/inicio");
            }
            else
            {
                ErrorMessage = result.Message ?? _locService.GetString("Register_Error");
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }

    [RelayCommand]
    private async Task BackToLoginAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}
