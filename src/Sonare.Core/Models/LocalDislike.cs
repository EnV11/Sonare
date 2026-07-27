namespace Sonare.Core.Models;

/// <summary>
/// LocalDislike class,
/// Used entirely as a template for serialisation to JSON.
/// </summary>
/// <param name="name">Name for the artist.</param>
/// <param name="locations">Locations for where the artist is disliked.</param>
public class LocalDislike(string name, List<string>? locations)
{
    /// <summary>
    /// Gets or Sets name of disliked Artist.
    /// </summary>
    public string Name { get; set; } = name;

    /// <summary>
    /// Gets or Sets locations Artist is disliked in.
    /// </summary>
    public List<string>? Locations { get; set; } = locations;
}