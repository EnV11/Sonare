using LiteDB;

namespace Sonare.Core.Models;

/// <summary>
/// Collection class,
/// Stores artists and recommendations.
/// </summary>
/// <param name="name">Name of Collection for initialisation.</param>
public class Collection(string name)
{
    /// <summary>
    /// Gets or Sets Unique ID, LiteDB sets upon creation.
    /// </summary>
    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>
    /// Gets or Sets name of Collection.
    /// </summary>
    public string Name { get; set; } = name;

    /// <summary>
    /// Gets list of Artist in Collection.
    /// </summary>
    public List<Artist> Artists { get; init; } = new List<Artist>();

    /// <summary>
    /// Gets or Sets list of Recommendation in Collection.
    /// </summary>
    public List<Recommendation> Recommendations { get; set; } = new List<Recommendation>();
}