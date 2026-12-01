using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LentSoft.Mobile.Services;

namespace LentSoft.Mobile.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly IApiService _apiService;
    private readonly ILocalizationService _locService;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsNotBusy => !IsBusy;

    public LoginViewModel(IApiService apiService, ILocalizationService locService)
    {
        _apiService = apiService;
        _locService = locService;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = _locService.GetString("Login_RequiredFields");
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var result = await _apiService.LoginAsync(Email.Trim(), Password);
            if (!string.IsNullOrWhiteSpace(result.Token))
            {
                await Shell.Current.GoToAsync("//main/inicio");
            }
            else
            {
                ErrorMessage = result.Message ?? _locService.GetString("Login_Error");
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

    [RelayCommand]
    private async Task GoToRegisterAsync()
    {
        await Shell.Current.GoToAsync("register");
    }

    [RelayCommand]
    private async Task ForgotPasswordAsync()
    {
        string? emailInput = await Shell.Current.DisplayPromptAsync(
            _locService.GetString("Login_ForgotTitle"),
            _locService.GetString("Login_ForgotPrompt"),
            _locService.GetString("Login_Send"),
            _locService.GetString("Login_Cancel"),
            "correo@ejemplo.com",
            keyboard: Keyboard.Email);

        if (!string.IsNullOrWhiteSpace(emailInput))
        {
            IsBusy = true;
            var sent = await _apiService.ForgotPasswordAsync(emailInput.Trim());
            IsBusy = false;
            await Shell.Current.DisplayAlert(
                _locService.GetString("Login_ForgotTitle"),
                _locService.GetString("Login_ForgotSent"),
                _locService.GetString("Understood"));
        }
    }
}
