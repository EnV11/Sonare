using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;

namespace Sonare.Core;

/// <summary>
/// Main Class.
/// </summary>
// ReSharper disable once ClassNeverInstantiated.Global
public class RecommendationEngine
{
    // get path to local app data directory depending on filesystem and OS (~/.local/share)
    private static readonly string LocalDataPath =
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // path to directory in ~/.local/share named Sonare (~/.local/share/Sonare)
    private static readonly string AppDir = Path.Combine(LocalDataPath, "Sonare");

    // path to data.json file within the Sonare dir (~/.local/share/Sonare/data.json)
    private static readonly string FilePath = Path.Combine(AppDir, "data.json");

    // allows access to secrets (API_KEY)
    private static readonly IConfigurationRoot Configuration = InitialiseConfigBuilder();

    // initialise a HttpClient for Http Requests
    private static readonly HttpClient Httpclient = new HttpClient();

    // option to indent json when writing to file in order to make it readable easily
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

    // PROCEDURES

    /// <summary>
    /// create an IConfigurationRoot object in order to access secrets.
    /// </summary>
    /// <returns>IConfigurationRoot object, sets a variable to the result, which is used to access secrets.</returns>
    private static IConfigurationRoot InitialiseConfigBuilder()
    {
        // import secrets for API Key in order to not place them in the code directly
         var configuration = new ConfigurationBuilder()
            .AddUserSecrets<RecommendationEngine>()
            .Build();

         return configuration;
    }

    /// <summary>
    /// Searches for Artists given a name.
    /// </summary>
    /// <param name="artistName">Search query.</param>
    /// <returns>A List of tuples containing the Artist Name and Mbid.</returns>
    public static async Task<List<(string Name, string Mbid)>> SearchAsync(string artistName)
    {
        var url = $"https://ws.audioscrobbler.com/2.0/?" +
                  $"method=artist.search&artist={Uri.EscapeDataString(artistName)}" +
                  $"&limit=15&api_key={Uri.EscapeDataString(Configuration["LASTFM_API_KEY"] ?? string.Empty)}" +
                  $"&format=json";

        // make http request
        using var response = await Httpclient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);

        var results = new List<(string Name, string Mbid)>();

        // navigate the response json using TryGetProperty
        if (doc.RootElement.TryGetProperty("results", out var resultsElement) &&
            resultsElement.TryGetProperty("artistmatches", out var matchesElement) &&
            matchesElement.TryGetProperty("artist", out var artistArrayElement) &&
            artistArrayElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var artist in artistArrayElement.EnumerateArray())
            {
                var name = artist.GetProperty("name").GetString() ?? string.Empty;
                var mbid = artist.TryGetProperty("mbid", out var mbidElement) ? mbidElement.GetString() ?? string.Empty : string.Empty;

                // prepared for binding to UI Elements
                results.Add((name, mbid));

                // temporary console output for troubleshooting
                Console.WriteLine($"{name}\t-\t{mbid}");
            }
        }

        return results;
    }

    /// <summary>
    /// Add an artist to the saved section.
    /// </summary>
    /// <param name="artistObj">Artist object to add.</param>
    public static async Task SaveAsync(Artist artistObj)
    {
        if (artistObj.Recommendations is null or { Count: 0 })
        {
            artistObj = await GetSimilarFromArtistAsync(artistObj);
        }

        // read the file into a jsonObject (node) and extract the "saved: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var savedArray = rootObject["saved"]!.AsArray();

        // serialise the Artist object into JSON and add it to the JSON array
        var newArtistNode = JsonSerializer.SerializeToNode(artistObj)!;
        savedArray.Add(newArtistNode);

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
    }

    /// <summary>
    /// Remove an artist from the saved section.
    /// </summary>
    /// <param name="artistName">Name of artist to remove.</param>
    public static async Task UnsaveAsync(string artistName)
    {
        // read the file into a jsonObject (node) and extract the "saved: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var savedArray = rootObject["saved"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove = savedArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), artistName, StringComparison.OrdinalIgnoreCase));

        // if itemToRemove is null, return
        if (itemToRemove is null) return;

        // remove the node from the array
        savedArray.Remove(itemToRemove);

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
    }

    /// <summary>
    /// Create an empty collection given name.
    /// </summary>
    /// <param name="collectionName">Name of collection to create.</param>
    public static async Task CreateCollectionAsync(string collectionName)
    {
        // create Collection instance
        var collection = new Collection(collectionName);

        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // check if there's an already existing node with the same name
        var exists = collectionArray.Any(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), collectionName, StringComparison.OrdinalIgnoreCase));

        // if it does exist, throw error and exit procedure
        if (exists) return;

        // serialise the Collection object into JSON and add it to the JSON array
        var newCollectionNode = JsonSerializer.SerializeToNode(collection)!;
        collectionArray.Add(newCollectionNode);

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
    }

    /// <summary>
    /// Rename a collection (requires old name and new name).
    /// </summary>
    /// <param name="oldName">Current name of the collection (before change).</param>
    /// <param name="newName">Name you wish to change the collection to.</param>
    public static async Task RenameCollectionAsync(string oldName, string newName)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // locate target collection to rename
        var itemToRename = collectionArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), oldName, StringComparison.OrdinalIgnoreCase));

        // check if the name is in use by a different collection
        var nameOccupied = collectionArray.Any(node =>
            node != itemToRename &&
            string.Equals(node?["Name"]?.GetValue<string>(), newName, StringComparison.OrdinalIgnoreCase));

        if (nameOccupied) return;

        // change the Name of the collection to newName
        itemToRename?["Name"] = newName;

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
    }

    /// <summary>
    /// Delete an entire collection given the name.
    /// </summary>
    /// <param name="collectionName">Name of collection to delete.</param>
    public static async Task DeleteCollectionAsync(string collectionName)
    {
        // read the file into a jsonObject (node) and extract the "collection: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove = collectionArray.FirstOrDefault(node =>
                string.Equals(node?["Name"]?.GetValue<string>(), collectionName, StringComparison.OrdinalIgnoreCase));

        // remove the node from the array
        collectionArray.Remove(itemToRemove);

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
    }

    /// <summary>
    /// Add an artist to the collection
    /// Automatically adds its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to add the artist to.</param>
    /// <param name="artistToAdd">Artist object to add to the collection.</param>
    public static async Task AddToCollectionAsync(string collectionName, Artist artistToAdd)
    {
        // read the file into a jsonObject (node) and extract the collections: [] section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // get the object of the collection with the desired name, and get the array of artists from that object
        var targetCollection = collectionArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), collectionName, StringComparison.OrdinalIgnoreCase))?
            .AsObject();

        var artistArray = targetCollection!["Artists"]!.AsArray();

        artistToAdd = await GetSimilarFromArtistAsync(artistToAdd);

        // add the artist to the array of artists
        artistArray.Add(JsonSerializer.SerializeToNode(artistToAdd));

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));

        await GetSimilarFromCollectionAsync(collectionName, 50);
    }

    /// <summary>
    /// Remove an artist from the collection
    /// Automatically removes its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to remove the artist from.</param>
    /// <param name="artistName">Name of artist to remove from the collection.</param>
    public static async Task RemoveFromCollectionAsync(string collectionName, string artistName)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // get the object of the collection with the desired name, and get the array of artists from that object
        var targetCollection = collectionArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), collectionName, StringComparison.OrdinalIgnoreCase))?
            .AsObject();

        var artistArray = targetCollection!["Artists"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove = artistArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), artistName, StringComparison.OrdinalIgnoreCase));

        // remove the artist name from the array of artists
        artistArray.Remove(itemToRemove);

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));

        await GetSimilarFromCollectionAsync(collectionName, 50);
    }

    /// <summary>
    /// Add an artist to the disliked section (do not recommend)
    /// Either global (don't recommend it anywhere) or local (don't recommend it in specified locations).
    /// </summary>
    /// <param name="global">Boolean value, true: remove from global section, false: remove from local section.</param>
    /// <param name="artistName">Name of the artist to remove.</param>
    /// <param name="location"> If global, not necessary, but if local this parameter contains the locations disallowed.</param>
    public static async Task DislikeAsync(bool global, string artistName, List<string>? location = null)
    {
        // read the file into a jsonObject (node) and extract the "disliked: []" section's node
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();

        var dislikedNode = rootObject["disliked"]!;
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();

        var existingLocalItem = localArray.FirstOrDefault(node =>
            string.Equals(node?["Name"]?.GetValue<string>(), artistName, StringComparison.OrdinalIgnoreCase));

        if (existingLocalItem is not null)
        {
            localArray.Remove(existingLocalItem);
        }

        if (global)
        {
            globalArray.Add(JsonValue.Create(artistName));
        }
        else
        {
            // instantiate the LocalDislike object so we can serialise it
            var dislikedArtist = new LocalDislike(artistName, location);

            // serialise the LocalDislike object into JSON and add it to the JSON array
            var localDislikeNode = JsonSerializer.SerializeToNode(dislikedArtist)!;
            localArray.Add(localDislikeNode);
        }

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));

        var collectionArray = rootObject["collections"]!.AsArray();
        foreach (var collection in collectionArray)
        {
            await GetSimilarFromCollectionAsync(collection!["Name"]!.GetValue<string>(), 50);
        }
    }

    /// <summary>
    /// Function to obtain recommendations given Artist object.
    /// </summary>
    /// <param name="artistInput">Artist object where recommendations is empty.</param>
    /// <returns>Full Artist object, containing recommendations.</returns>
    public static async Task<Artist> GetSimilarFromArtistAsync(Artist artistInput)
    {
        var url = $"https://ws.audioscrobbler.com/2.0/?" +
                  $"method=artist.getSimilar&artist={Uri.EscapeDataString(artistInput.Name)}" +
                  $"&limit=50&api_key={Uri.EscapeDataString(Configuration["LASTFM_API_KEY"] ?? string.Empty)}" +
                  $"&format=json";

        using var response = await Httpclient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);

        // if none of the properties exist, return as a failure
        if (!doc.RootElement.TryGetProperty("similarartists", out var similarElement) ||
            !similarElement.TryGetProperty("artist", out var artistArrayElement) ||
            artistArrayElement.ValueKind != JsonValueKind.Array)
        {
            return artistInput;
        }

        // for every artist in the JsonElement array, extract the name, mbid and score
        foreach (JsonElement artist in artistArrayElement.EnumerateArray())
        {
            var name = artist.GetProperty("name").GetString() ?? string.Empty;
            var mbid = artist.TryGetProperty("mbid", out var mbidElement) && mbidElement.ValueKind != JsonValueKind.Null
                ? mbidElement.GetString() ?? string.Empty
                : string.Empty;

            var match = 0.0d;
            if (artist.TryGetProperty("match", out var matchElement))
            {
                double.TryParse(matchElement.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out match);
            }

            artistInput.Recommendations.Add(new Recommendation(name, mbid, match));
        }

        // return the Artist object.
        return artistInput;
    }

    /// <summary>
    /// Accumulate cached recommendations from each artist and normalise into a 0-100 score.
    /// Runs automatically upon AddToCollection() or RemoveFromCollection().
    /// </summary>
    /// <param name="collectionName">Name of collection focussed.</param>
    /// <param name="maxResults">Maximum number of results to return.</param>
    private static async Task GetSimilarFromCollectionAsync(string collectionName, int maxResults)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array and local dislikes array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();

        var collectionArray = rootObject["collections"]!.AsArray();
        var dislikedNode = rootObject["disliked"]!;

        // extract the global and local array from the disliked node
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();

        // get the object of the collection with the desired name, and deserialise the collection into a Collection object in memory
        var presentWorkingCollection = collectionArray
            .FirstOrDefault(node => string.Equals(node?["Name"]?.GetValue<string>(), collectionName, StringComparison.OrdinalIgnoreCase))?
            .AsObject();

        var collectionMemory = presentWorkingCollection.Deserialize<Collection>();
        if (collectionMemory?.Artists is null) return;

        var globalDislikes = globalArray
            .Select(node => node?.GetValue<string>())
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var localDislikes = localArray
            .Where(node => node?["Locations"]?.AsArray()
                .Any(loc => string.Equals(
                    loc?.GetValue<string>(),
                    collectionName,
                    StringComparison.OrdinalIgnoreCase)) ?? false)
            .Select(node => node?["Name"]?.GetValue<string>())
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingArtists = collectionMemory.Artists
            .Select(a => a.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var normalisedRecommendations = collectionMemory.Artists
            .SelectMany(artist => artist.Recommendations)
            .Where(rec => IsAllowed(rec.Name))
            .GroupBy(x => new { x.Name, x.Mbid })
            .Select(g => new Recommendation(
                g.Key.Name,
                g.Key.Mbid,
                Sigmoid(g.Average(x => x.Score))))
            .OrderByDescending(x => x.Score)
            .Take(maxResults)
            .ToList();

        var recsArray = presentWorkingCollection!["Recommendations"]!.AsArray();

        // clear all outdated recommendations from the recommendations section
        recsArray.Clear();

        // add the recommendations to the recommendations section
        for (var count = 0; count < normalisedRecommendations.Count; count++)
        {
            if (count >= maxResults)
            {
                break;
            }

            recsArray.Add(JsonSerializer.SerializeToNode(
                normalisedRecommendations[count]));
        }

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));
        return;

        // sigmoid function implementation
        double Sigmoid(double rawScore) => Math.Round(100 / (1 + Math.Exp(-5 * (rawScore - 0.3))));

        // helper function to check if a recommendation is allowed
        bool IsAllowed(string recName) =>
            !string.IsNullOrEmpty(recName) &&
            !globalDislikes.Contains(recName) &&
            !localDislikes.Contains(recName) &&
            !existingArtists.Contains(recName);
    }

    /// <summary>
    /// Procedure to remove an artist from the disliked section.
    /// </summary>
    /// <param name="global">Boolean value, true: remove from global section, false: remove from local section.</param>
    /// <param name="artistName">Name of the artist to remove.</param>
    public static async Task UnDislikeAsync(bool global, string artistName)
    {
        // read the file into a jsonObject (node) and extract the "disliked: []" section's node
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();
        var dislikedNode = rootObject["disliked"]!;

        // extract the global and local array from the disliked node
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();

        if (global)
        {
            // locate the node of the item for removal
            var itemToRemove = globalArray.FirstOrDefault(node =>
                string.Equals(node!.GetValue<string>(), artistName, StringComparison.OrdinalIgnoreCase));

            // remove the node from the global array
            globalArray.Remove(itemToRemove);
        }
        else
        {
            // locate the node of the item for removal
            var itemToRemoveLocal =
                localArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == artistName);

            // remove the node from the local array
            localArray.Remove(itemToRemoveLocal);
        }

        // write the json back to the file
        await File.WriteAllTextAsync(FilePath, rootObject.ToJsonString(Options));

        foreach (var collection in collectionArray)
        {
            await GetSimilarFromCollectionAsync(collection?["Name"]?.GetValue<string>()!, 50);
        }
    }

    /// <summary>
    /// Temporary procedure for testing functionality in console.
    /// </summary>
    public static async void Execute()
    {
        // MAIN PROGRAM LOOP
        while (true)
        {
            Console.WriteLine("Do you want to:\n\t1. Search\n\t2. Save\n\t3. Unsave\n\t4. Create Collection\n\t5. Rename Collection\n\t6. Delete Collection\n\t7. Add artist to collection\n\t8. Remove artist from collection\n\t9. Get recommendations of artist\n\t10. Dislike artist\n\t11. Un-Dislike artist");
            var userChoice = Console.ReadLine();
            switch (userChoice)
            {
                case null:
                    break;
                default:
                    return;
                case "1":
                {
                    Console.WriteLine("Enter an artists name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    await SearchAsync(artistName);
                    break;
                }

                case "2":
                {
                    Console.WriteLine("Enter an artists name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    var artistToSave = new Artist(artistName, "abcd_mbid");
                    await SaveAsync(artistToSave);
                    break;
                }

                case "3":
                {
                    Console.WriteLine("Enter an artists name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    await UnsaveAsync(artistName);
                    break;
                }

                case "4":
                {
                    Console.WriteLine("Enter the name of your new collection: ");
                    var collectionName = Console.ReadLine();
                    if (collectionName == null)
                    {
                        continue;
                    }

                    await CreateCollectionAsync(collectionName);
                    break;
                }

                case "5":
                {
                    Console.WriteLine("Enter the previous name: ");
                    var prevName = Console.ReadLine();
                    if (prevName == null)
                    {
                        continue;
                    }

                    Console.WriteLine("Enter the new name: ");
                    var nowName = Console.ReadLine();
                    if (nowName == null)
                    {
                        continue;
                    }

                    await RenameCollectionAsync(prevName, nowName);
                    break;
                }

                case "6":
                {
                    Console.WriteLine("Enter a collection's name: ");
                    var collectionName = Console.ReadLine();
                    if (collectionName == null)
                    {
                        continue;
                    }

                    await DeleteCollectionAsync(collectionName);
                    break;
                }

                case "7":
                {
                    Console.WriteLine("Enter a collection's name: ");
                    var collectionName = Console.ReadLine();
                    if (collectionName == null)
                    {
                        continue;
                    }

                    Console.WriteLine("Enter an artist's name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    var artistInstance = new Artist(artistName, "abcd_mbid");

                    await AddToCollectionAsync(collectionName, artistInstance);
                    break;
                }

                case "8":
                {
                    Console.WriteLine("Enter a collection's name: ");
                    var collectionName = Console.ReadLine();
                    if (collectionName == null)
                    {
                        continue;
                    }

                    Console.WriteLine("Enter an artist's name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    await RemoveFromCollectionAsync(collectionName, artistName);
                    break;
                }

                case "9":
                {
                    Console.WriteLine("Enter an artists name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    var artistInput = new Artist(artistName, "abcd_mbid");

                    artistInput = await GetSimilarFromArtistAsync(artistInput);
                    foreach (var rec in artistInput.Recommendations)
                    {
                        Console.WriteLine($"{rec.Name}, {rec.Mbid}, {rec.Score}");
                    }

                    break;
                }

                case "10":
                {
                    Console.WriteLine("Do you want to Global dislike or Local dislike (G/any): ");
                    var globalChoice = Console.ReadLine();
                    if (globalChoice == null)
                    {
                        globalChoice = "g";
                    }
                    else if (globalChoice.ToUpper() != "G")
                    {
                        globalChoice = "l";
                    }

                    Console.WriteLine("Enter an artist's name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    if (globalChoice.ToUpper() == "G")
                    {
                        await DislikeAsync(true, artistName);
                        continue;
                    }

                    var localDislikeLocations = new List<string>();
                    while (true)
                    {
                        Console.WriteLine("Enter a collections's name or \"q\" to stop");
                        var collectionName = Console.ReadLine();

                        if (collectionName?.ToUpper() == "Q")
                        {
                            break;
                        }
                        else if (collectionName == null)
                        {
                            continue;
                        }

                        localDislikeLocations.Add(collectionName);
                    }

                    await DislikeAsync(false, artistName, localDislikeLocations);
                    break;
                }

                case "11":
                {
                    Console.WriteLine("Do you want to Global un-dislike or Local un-dislike (G/any): ");
                    var globalChoice = Console.ReadLine();
                    if (globalChoice == null)
                    {
                        globalChoice = "g";
                    }
                    else if (globalChoice.ToUpper() != "G")
                    {
                        globalChoice = "l";
                    }

                    Console.WriteLine("Enter an artist's name: ");
                    var artistName = Console.ReadLine();
                    if (artistName == null)
                    {
                        continue;
                    }

                    if (globalChoice.ToUpper() == "G")
                    {
                        await UnDislikeAsync(true, artistName);
                        continue;
                    }

                    await UnDislikeAsync(false, artistName);
                    break;
                }
            }
        }
    }
}

// CLASSES

/// <summary>
/// Artist class,
/// Primarily used for Serialisation to JSON.
/// </summary>
/// <param name="name">Name of Artist for initialisation.</param>
/// <param name="mbid">MBid of Artist for MusicBrainz API / Obtaining images.</param>
public class Artist(string name, string mbid)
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
}

/// <summary>
/// Recommendation class,
/// Used for recommendations of artists (from artists OR collections).
/// </summary>
/// <param name="name">Name of Artist for initialisation.</param>
/// <param name="mbid">MBid of Artist for MusicBrainz API / Obtaining images.</param>
/// <param name="score">Score of Artist for rating suggestions.</param>
public class Recommendation(string name, string? mbid, double score)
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
}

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