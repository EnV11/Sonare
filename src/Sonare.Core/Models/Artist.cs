namespace Sonare.Core.Models;

/// <summary>
/// Artist class,
/// Primarily used for DB Storage.
/// </summary>
/// <param name="name">Name of Artist for initialisation.</param>
/// <param name="mbid">MBid of Artist for MusicBrainz API / Obtaining images.</param>
/// <param name="image">URL of Artist's image.</param>
public class Artist(string name, string mbid, string image)
{
    /// <summary>
    /// Gets or Sets name of Artist.
    /// </summary>
    public string Name { get; set; } = name;

    /// <summary>
    /// Gets or Sets MBid of Artist.
    /// </summary>
    public string Mbid { get; set; } = mbid;

    /// <summary>
    /// Gets or Sets list of recommendations of Artist.
    /// </summary>
    public List<Recommendation> Recommendations { get; set; } = new List<Recommendation>();

    /// <summary>
    /// Gets or Sets image of Artist.
    /// </summary>
    public string Image { get; set; } = image;
}