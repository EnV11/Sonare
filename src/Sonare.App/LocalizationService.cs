namespace Sonare.App;

using Microsoft.JSInterop;
using System.Globalization;
using System.Threading.Tasks;
using System.Net.Http.Json;

public class LocalizationService
{
    private Dictionary<string, string> _translations = new();
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;

    public string CurrentLanguage => _currentLanguage;
    
    private string _currentLanguage = CultureInfo.CurrentCulture.TwoLetterISOLanguageName switch
    {
        "en" or "de" or "nl" or "ru" or "es" or "fr" or "af" or "zh" => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
            CultureInfo.CurrentCulture.TwoLetterISOLanguageName),
        _ => "En"
    };

    public LocalizationService(IJSRuntime jsRuntime, HttpClient httpClient)
    {
        _jsRuntime = jsRuntime;
        _httpClient = httpClient;
    }

    public async Task LoadLanguageAsync(string language)
    {
        try
        {
            var dict =
                await _httpClient.GetFromJsonAsync<Dictionary<string, string>>($"i18n/{language.ToLower()}.json");
            if (dict is not null)
            {
                _translations = dict;
                _currentLanguage = language;
            }
            
            await _jsRuntime.InvokeVoidAsync("setAppLanguage", language.ToLower());
        }
        catch
        {
            
        }

        OnChange?.Invoke();
    } 
    
    public string L(string key) => _translations.TryGetValue(key, out var value) ? value : key;
    public event Action? OnChange;
}