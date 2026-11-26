using Sonare.Core.Models;

namespace Sonare.Core;

public class SearchResultsCache
{
    private readonly Dictionary<string, List<Artist>> _cache = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string query, out List<Artist> artists)
    {
        var key = query.Trim();
        if (!string.IsNullOrWhiteSpace(key) && _cache.TryGetValue(key, out var cached))
        {
            artists = cached;
            return true;
        }

        artists = new List<Artist>();
        return false;
    }

    public void Set(string query, List<Artist> artists)
    {
        var key = query.Trim();
        if (!string.IsNullOrWhiteSpace(key))
        {
            _cache[key] = artists;
        }
    }

    public void Clear() => _cache.Clear();
}