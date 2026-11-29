namespace LentSoft.Mobile.Services;

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    event EventHandler? LanguageChanged;

    string this[string key] { get; }
    void SetLanguage(string langCode);
    string GetString(string key);
    string TranslateProductTitle(string originalTitle);
}
