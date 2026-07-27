using System.Globalization;
using System.Text.Json;
using LiteDB;
using Microsoft.Extensions.Configuration;
using Sonare.Core.Models;

namespace Sonare.Core;

/// <summary>
/// Main Class for backend handling.
/// </summary>
// ReSharper disable once ClassNeverInstantiated.Global
public class RecommendationEngine
{
    // allows access to secrets (API_KEY)
    private static readonly IConfigurationRoot Configuration = InitialiseConfigBuilder();

    // initialise a HttpClient for Http Requests
    private static readonly HttpClient Httpclient = new HttpClient();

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

        // navigate the response JSON using TryGetProperty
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
        // if the recommendations are empty, then populate the recommendations
        if (artistObj.Recommendations is null or { Count: 0 })
            artistObj = await GetSimilarFromArtistAsync(artistObj);

        // write the artist to the saved collection in data.db
        using var db = DbManager.GetDatabase();
        var saved = db.GetCollection<Artist>("saved");
        saved.Insert(artistObj);
    }

    /// <summary>
    /// Remove an artist from the saved section.
    /// </summary>
    /// <param name="artistName">Name of artist to remove.</param>
    public static void Unsave(string artistName)
    {
        var db = DbManager.GetDatabase();
        var saved = db.GetCollection<Artist>("saved");

        // remove an artist from the saved collection in data.db
        saved.DeleteMany(artist =>
            artist.Name.Equals(artistName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Create an empty collection given name.
    /// </summary>
    /// <param name="collectionName">Name of collection to create.</param>
    public static void CreateCollection(string collectionName)
    {
        var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // if a collection with the same name exists, then return error
        if (collections.Exists(c => c.Name.Equals(collectionName, StringComparison.OrdinalIgnoreCase)))
            return;

        // add the empty Collection to the collections collection in data.db
        var newCollection = new Collection(collectionName);
        collections.Insert(newCollection);
    }

    /// <summary>
    /// Rename a collection (requires old name and new name).
    /// </summary>
    /// <param name="oldName">Current name of the collection (before change).</param>
    /// <param name="newName">Name you wish to change the collection to.</param>
    public static void RenameCollection(string oldName, string newName)
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // if a collection with the same name exists, then return error
        if (collections.Exists(c => c.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
            return;

        var targetCollection = collections.FindOne(c =>
            c.Name.Equals(oldName, StringComparison.OrdinalIgnoreCase));
        if (targetCollection is null) return;

        // update the name of the collection
        targetCollection.Name = newName;
        collections.Update(targetCollection);
    }

    /// <summary>
    /// Delete an entire collection given the name.
    /// </summary>
    /// <param name="collectionName">Name of collection to delete.</param>
    public static void DeleteCollection(string collectionName)
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // delete the collection where the name is equivalent to collectionName
        collections.DeleteMany(c => c.Name.Equals(collectionName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Add an artist to the collection
    /// Automatically adds its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to add the artist to.</param>
    /// <param name="artistToAdd">Artist object to add to the collection.</param>
    public static async Task AddToCollectionAsync(string collectionName, Artist artistToAdd)
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        var targetCollection = collections.FindOne(c =>
                c.Name.Equals(collectionName, StringComparison.OrdinalIgnoreCase));

        if (targetCollection is null) return;

        // gets recommendations of artist if they're empty
        if (artistToAdd.Recommendations is null or { Count: 0 })
            artistToAdd = await GetSimilarFromArtistAsync(artistToAdd);

        targetCollection.Artists.Add(artistToAdd);
        collections.Update(targetCollection);

        GetSimilarFromCollection(collectionName, 50);
    }

    /// <summary>
    /// Remove an artist from the collection
    /// Automatically removes its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to remove the artist from.</param>
    /// <param name="artistName">Name of artist to remove from the collection.</param>
    public static void RemoveFromCollectionAsync(string collectionName, string artistName)
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        var targetCollection = collections.FindOne(c =>
            c.Name.Equals(collectionName, StringComparison.OrdinalIgnoreCase));

        if (targetCollection is null) return;

        // remove artist with the same name as artistName
        int removedCount = targetCollection.Artists.RemoveAll(a =>
            a.Name.Equals(artistName, StringComparison.OrdinalIgnoreCase));

        // if it didn't remove anything for whatever reason, return as to not waste time refreshing the recommendations
        if (removedCount == 0) return;
        GetSimilarFromCollection(collectionName, 50);
    }

    /// <summary>
    /// Add an artist to the disliked section (do not recommend)
    /// Either global (don't recommend it anywhere) or local (don't recommend it in specified locations).
    /// </summary>
    /// <param name="global">Boolean value, true: remove from global section, false: remove from local section.</param>
    /// <param name="artistName">Name of the artist to remove.</param>
    /// <param name="location"> If global, not necessary, but if local this parameter contains the locations disallowed.</param>
    public static void Dislike(bool global, string artistName, List<string>? location = null)
    {
        using var db = DbManager.GetDatabase();

        // if the dislike (global or local) is in localDislikes, delete it from localDislikes
        var localDislikes = db.GetCollection<LocalDislike>("localDislikes");
        localDislikes.DeleteMany(x =>
            x.Name.Equals(artistName, StringComparison.OrdinalIgnoreCase));

        if (global)
        {
            // add it into globalDislikes
            var globalDislikes = db.GetCollection<GlobalDislike>("globalDislikes");

            globalDislikes.Insert(new GlobalDislike(artistName));
        }
        else
        {
            // add it into localDislikes
            localDislikes.Insert(new LocalDislike(artistName, location));
        }

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // refresh the recommendations of every collection
        foreach (var collection in collections.FindAll())
        {
            GetSimilarFromCollection(collection.Name, 50);
        }
    }

    /// <summary>
    /// Function to obtain recommendations given Artist object.
    /// </summary>
    /// <param name="artistInput">Artist object where recommendations is empty.</param>
    /// <returns>Full Artist object, containing recommendations.</returns>
    public static async Task<Artist> GetSimilarFromArtistAsync(Artist artistInput)
    {
        if (artistInput.Recommendations.Any()) return artistInput;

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
    private static void GetSimilarFromCollection(string collectionName, int maxResults)
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        var targetCollection = collections.FindOne(c =>
            c.Name.Equals(collectionName, StringComparison.OrdinalIgnoreCase));

        // if there are no artists, set the recommendations to empty and return
        if (targetCollection.Artists is null or { Count: 0 })
        {
            targetCollection.Recommendations = new List<Recommendation>();
            collections.Update(targetCollection);
            return;
        }

        // all artists that are disliked globally
        var globalDislikes = db.GetCollection<GlobalDislike>("globalDislikes")
            .FindAll()
            .Select(node => node.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // all locally disliked (where this collection is a location) artists
        var localDislikes = db.GetCollection<LocalDislike>("localDislikes")
            .Find(x => x.Locations!.Any(loc =>
                loc.Equals(collectionName, StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // all artists in this collection
        var existingArtists = targetCollection.Artists
            .Select(a => a.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // get recommendations of collection
        var normalisedRecommendations = targetCollection.Artists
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

        targetCollection.Recommendations = normalisedRecommendations;
        collections.Update(targetCollection);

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
    public static void UnDislike(bool global, string artistName)
    {
        using var db = DbManager.GetDatabase();

        if (global)
        {
            // delete the artist with name = artistName from globalDislikes
            var globalDislikes = db.GetCollection<GlobalDislike>("globalDislikes");
            globalDislikes.DeleteMany(x =>
                x.Name.Equals(artistName, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            // delete the artist with name = artistName from localDislikes
            // to update locations of localDislikes, Dislike is ran instead with the name and locations desired
            var localDislikes = db.GetCollection<LocalDislike>("localDislikes");
            localDislikes.DeleteMany(x =>
                x.Name.Equals(artistName, StringComparison.OrdinalIgnoreCase));
        }

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // update all collections
        foreach (var collection in collections.FindAll())
        {
            GetSimilarFromCollection(collection.Name, 50);
        }
    }

    /// <summary>
    /// View each saved artist.
    /// </summary>
    public static void ViewSaved()
    {
        using var db = DbManager.GetDatabase();
        var saved = db.GetCollection<Artist>("saved");

        // (temporary) view Name, Mbid and Recommendations of every saved artist
        foreach (var i in saved.FindAll())
        {
            Console.WriteLine($"{i.Name} - {i.Mbid} - {i.Recommendations}");
        }

        // will be: RETURN List<Artist>.
    }

    /// <summary>
    /// View each collection.
    /// </summary>
    public static void ViewCollections()
    {
        using var db = DbManager.GetDatabase();

        // yo dawg i heard you like collections soo i got a "collections" collection of Collection for your "collections"
        ILiteCollection<Collection> collections = db.GetCollection<Collection>("collections");

        // (temporary) view Name, Artists and Recommendations of every collection
        foreach (var i in collections.FindAll())
        {
            Console.Write(i.Name + "\n");
            foreach (var j in i.Artists)
            {
                Console.Write($"{j.Name}, ");
            }

            Console.Write("\n");
            foreach (var k in i.Recommendations)
            {
                Console.Write(k.Name + ", ");
            }

            Console.WriteLine("\n\n");
        }

        // will be: RETURN List<Collection>.
    }

    /// <summary>
    /// View each dislike.
    /// </summary>
    public static void ViewDislikes()
    {
        using var db = DbManager.GetDatabase();

        var globalDislikes = db.GetCollection<GlobalDislike>("globalDislikes");
        var localDislikes = db.GetCollection<LocalDislike>("localDislikes");

        // (temporary) view Name of all artists
        Console.WriteLine("Global:");
        foreach (var i in globalDislikes.FindAll())
        {
            Console.WriteLine($"\t{i.Name}");
        }

        Console.WriteLine("Local:");
        foreach (var i in localDislikes.FindAll())
        {
            Console.WriteLine($"\t{i.Name} - {i.Locations}");
        }

        // will be: RETURN (List<GlobalDislike>, List<LocalDislike>).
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
                    ViewSaved();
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

                    Unsave(artistName);
                    ViewSaved();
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

                    CreateCollection(collectionName);
                    ViewCollections();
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

                    RenameCollection(prevName, nowName);
                    ViewCollections();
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

                    DeleteCollection(collectionName);
                    ViewCollections();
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
                    ViewCollections();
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

                    RemoveFromCollectionAsync(collectionName, artistName);
                    ViewCollections();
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
                        Dislike(true, artistName);
                        ViewDislikes();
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

                        if (collectionName == null)
                        {
                            continue;
                        }

                        localDislikeLocations.Add(collectionName);
                    }

                    Dislike(false, artistName, localDislikeLocations);
                    ViewDislikes();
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
                        UnDislike(true, artistName);
                        ViewDislikes();
                        continue;
                    }

                    UnDislike(false, artistName);
                    ViewDislikes();
                    break;
                }
            }
        }
    }
}