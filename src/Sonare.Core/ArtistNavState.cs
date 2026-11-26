using Sonare.Core.Models;

namespace Sonare.Core;

public class ArtistNavState
{
    private readonly Stack<(Artist Artist, string ReturnUrl)> _history = new();

    public Artist? SelectedArtist => _history.Count > 0 ? _history.Peek().Artist : null;
    public string ReturnUrl => _history.Count > 0 ? _history.Peek().ReturnUrl : "/";

    public void OpenRoot(Artist artist, string returnUrl)
    {
        _history.Clear();
        _history.Push((artist, string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl));
    }

    public void PushArtist(Artist nextArtist)
    {
        _history.Push((nextArtist, "/artist"));
    }

    public bool TryPopToPreviousArtist(out Artist? previousArtist)
    {
        if (_history.Count > 1)
        {
            _history.Pop();
            previousArtist = _history.Peek().Artist;
            return true;
        }

        previousArtist = null;
        return false;
    }

    public void Clear() => _history.Clear();
}