namespace Sonare.Core;

using System.Text.Json;
using Microsoft.JSInterop;

public class LocalizationService
{
    private Dictionary<string, string> _translations = new();
    private readonly IJSRuntime
}