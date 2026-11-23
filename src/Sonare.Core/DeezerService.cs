using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Sonare.Core;

/// <summary>
/// Class for interfacing with the deezer API.
/// Used for artist images.
/// </summary>
public class DeezerService
{
    private static readonly HttpClient Httpclient = new HttpClient();

    /// <summary>
    /// Searches for the image associated with an artist given the name.
    /// </summary>
    /// <param name="name">Artist's name.</param>
    /// <returns>The URL of the image.</returns>
    public async Task<string> GetArtistImageAsync(string name)
    {
        try
        {
            var requestUrl = $"https://api.deezer.com/search/artist?q={Uri.EscapeDataString(name)}&limit=1";
            var result = await Httpclient.GetFromJsonAsync<DeezerResponse>(requestUrl);
            var value = result?.Data?.FirstOrDefault()?.PictureMedium;

            value = string.IsNullOrEmpty(value) ?
                "https://cdn-images.dzcdn.net/images/artist/295aee35665dea15cd46961339b861cc/250x250-000000-80-0-0.jpg"
                : value;

            return value;
        }
        catch
        {
            return "https://cdn-images.dzcdn.net/images/artist/295aee35665dea15cd46961339b861cc/250x250-000000-80-0-0.jpg";
        }
    }

    private record DeezerResponse(
        [property: JsonPropertyName("data")]
        List<DeezerArtist>? Data);

    private record DeezerArtist(
        [property: JsonPropertyName("picture_medium")]
        string? PictureMedium);
}