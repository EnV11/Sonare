namespace Sonare.Core.Models;

/// <summary>
/// Collection class,
/// Stores artists and recommendations.
/// </summary>
/// <param name="name">Name of Collection for initialisation.</param>
public class Collection(string name)
{
    /// <summary>
    /// Gets name of Collection.
    /// </summary>
    public string Name { get; init; } = name;

    /// <summary>
    /// Gets list of Artist in Collection.
    /// </summary>
    public List<Artist> Artists { get; init; } = new List<Artist>();

    /// <summary>
    /// Gets list of Recommendation in Collection.
    /// </summary>
    public List<Recommendation> Recommendations { get; } = new List<Recommendation>();
}