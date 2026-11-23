namespace Sonare.Core.Models;

/// <summary>
/// Recommendation class,
/// Used for recommendations of artists (from artists OR collections).
/// </summary>
/// <param name="name">Name of Artist for initialisation.</param>
/// <param name="mbid">MBid of Artist for MusicBrainz API / Obtaining images.</param>
/// <param name="score">Score of Artist for rating suggestions.</param>
/// <param name="image">URL of Artist's image.</param>
public class Recommendation(string name, string? mbid, double score, string image)
{
    /// <summary>
    /// Gets or Sets name of Recommendation.
    /// </summary>
    public string Name { get; set; } = name;

    /// <summary>
    /// Gets or Sets MBid of Recommendation.
    /// </summary>
    public string? Mbid { get; set; } = mbid;

    /// <summary>
    /// Gets or Sets Score of Recommendation.
    /// </summary>
    public double Score { get; set; } = score;

    /// <summary>
    /// Gets or Sets image of Recommendation.
    /// </summary>
    public string Image { get; set; } = image;
}