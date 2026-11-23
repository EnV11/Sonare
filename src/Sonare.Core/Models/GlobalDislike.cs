namespace Sonare.Core.Models;

/// <summary>
/// GlobalDislike wrapper for string for storing in LiteDB.
/// </summary>
/// <param name="name">Name of dislike.</param>
public class GlobalDislike(string name)
{
    /// <summary>
    /// Gets or sets name of dislike.
    /// </summary>
    public string Name { get; set; } = name;
}