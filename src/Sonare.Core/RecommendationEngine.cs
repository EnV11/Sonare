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
    /// <returns>Task / void, allows async to carry.</returns>
    public static async Task Search(string artistName)
    {
        // set up parameters for the http request to the artist.search endpoint
        var parameters = new Dictionary<string, string>
        {
            { "method", "artist.search" },
            { "artist", artistName },
            { "limit", "15" },
            { "api_key", Configuration["LASTFM_API_KEY"] ?? string.Empty },
        };

        // encode the parameters into url encoding and append to the url, alongside &format=json to obtain the response in json
        using var content = new FormUrlEncodedContent(parameters);
        var query = await content.ReadAsStringAsync();
        var url = $"https://ws.audioscrobbler.com/2.0/?{query}&format=json";

        // make the request to the url and get raw response text
        var response = await Httpclient.GetAsync(url);
        var responseTextJson = await response.Content.ReadAsStringAsync();

        // parse raw response text into a json document in order to manipulate it
        using JsonDocument doc = JsonDocument.Parse(responseTextJson);

        // get the JsonElement array of the contents of the required property "artist"
        var artistArray = doc.RootElement
            .GetProperty("results")
            .GetProperty("artistmatches")
            .GetProperty("artist");

        // for every artist in the JsonElement array, extract the name and mbid
        foreach (JsonElement artist in artistArray.EnumerateArray())
        {
            var name = artist.GetProperty("name").GetString() ?? string.Empty;
            var mbid = string.Empty;
            if (artist.TryGetProperty("mbid", out JsonElement mbidElement) &&
                mbidElement.ValueKind != JsonValueKind.Null)
            {
                mbid = mbidElement.GetString();
            }

            // To implement - return list of Artist object to bind to elements
            Console.WriteLine($"{name} - {mbid}");
        }
    }

    /// <summary>
    /// Add an artist to the saved section.
    /// </summary>
    /// <param name="artistObj">Artist object to add.</param>
    /// <returns>Task / void, allows await to carry.</returns>
    public static async Task Save(Artist artistObj)
    {
        if (artistObj.Recommendations.Count == 0)
        {
            artistObj = await GetSimilarFromArtist(artistObj);
        }

        Console.WriteLine($"{artistObj.Recommendations.Count}");

        // read the file into a jsonObject (node) and extract the "saved: []" section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var savedArray = rootObject["saved"]!.AsArray();

        // serialise the Artist object into JSON and add it to the JSON array
        var newArtistNode = JsonSerializer.SerializeToNode(artistObj)!;
        savedArray.Add(newArtistNode);

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        await File.WriteAllTextAsync(FilePath, updatedJson);
    }

    /// <summary>
    /// Remove an artist from the saved section.
    /// </summary>
    /// <param name="artistName">Name of artist to remove.</param>
    public static void Unsave(string artistName)
    {
        // read the file into a jsonObject (node) and extract the "saved: []" section's array
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var savedArray = rootObject["saved"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove = savedArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == artistName);

        // remove the node from the array
        savedArray.Remove(itemToRemove);

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);
    }

    /// <summary>
    /// Create an empty collection given name.
    /// </summary>
    /// <param name="collectionName">Name of collection to create.</param>
    public static void CreateCollection(string collectionName)
    {
        // create Collection instance
        var collection = new Collection(collectionName);

        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // check if there's an already existing node with the same name
        var checkExists =
            collectionArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName);

        // if it does exist, throw error and exit procedure
        if (checkExists != null)
        {
            Console.WriteLine("name already exists, choose a different name.");
            return;
        }

        // serialise the Collection object into JSON and add it to the JSON array
        var newCollectionNode = JsonSerializer.SerializeToNode(collection)!;
        collectionArray.Add(newCollectionNode);

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);
    }

    /// <summary>
    /// Rename a collection (requires old name and new name).
    /// </summary>
    /// <param name="oldName">Current name of the collection (before change).</param>
    /// <param name="newName">Name you wish to change the collection to.</param>
    public static void RenameCollection(string oldName, string newName)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // check if there's an already existing node with the same name
        var checkExists = collectionArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == newName);

        // if it does exist, throw error and exit procedure
        if (checkExists != null)
        {
            Console.WriteLine("name already exists, choose a different name.");
            return;
        }

        // locate the node of the collection for renaming
        var itemToRename = collectionArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == oldName);

        // change the Name of the collection to newName
        itemToRename?["Name"] = newName;

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);
    }

    /// <summary>
    /// Delete an entire collection given the name.
    /// </summary>
    /// <param name="collectionName">Name of collection to delete.</param>
    public static void DeleteCollection(string collectionName)
    {
        // read the file into a jsonObject (node) and extract the "collection: []" section's array
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove =
            collectionArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName);

        // remove the node from the array
        collectionArray.Remove(itemToRemove);

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);
    }

    /// <summary>
    /// Add an artist to the collection
    /// Automatically adds its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to add the artist to.</param>
    /// <param name="artistToAdd">Artist object to add to the collection.</param>
    public static async void AddToCollection(string collectionName, Artist artistToAdd)
    {
        // read the file into a jsonObject (node) and extract the collections: [] section's array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // get the object of the collection with the desired name, and get the array of artists from that object
        var collectionToAddArtist = collectionArray
            .FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName)?.AsObject();
        var artistArray = collectionToAddArtist?["Artists"]!.AsArray();

        artistToAdd = await GetSimilarFromArtist(artistToAdd, collectionName);

        // add the artist to the array of artists
        artistArray?.Add(JsonSerializer.SerializeToNode(artistToAdd));

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        await File.WriteAllTextAsync(FilePath, updatedJson);

        GetSimilarFromCollection(collectionName, 50);
    }

    /// <summary>
    /// Remove an artist from the collection
    /// Automatically removes its recommendations and updates the collection.
    /// </summary>
    /// <param name="collectionName">Name of collection to remove the artist from.</param>
    /// <param name="artistName">Name of artist to remove from the collection.</param>
    public static void RemoveFromCollection(string collectionName, string artistName)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // get the object of the collection with the desired name, and get the array of artists from that object
        var collectionToAddArtist = collectionArray
            .FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName)?.AsObject();
        var artistArray = collectionToAddArtist?["Artists"]!.AsArray();

        // locate the node of the item for removal
        var itemToRemove = artistArray?.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == artistName);

        // remove the artist name from the array of artists
        artistArray?.Remove(itemToRemove);

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);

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
        // read the file into a jsonObject (node) and extract the "disliked: []" section's node
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var dislikedNode = rootObject["disliked"]!;

        // extract the global and local array from the disliked node
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();

        if (global)
        {
            // if the artist is in a local exclusion list, remove it so only the global remains
            if (localArray.Any(artist => artist?["Name"]?.GetValue<string>() == artistName))
            {
                var itemToRemove =
                    localArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == artistName);
                localArray.Remove(itemToRemove);
            }

            // serialise the string into json and add it to the global array
            var globalDislikeElement = JsonSerializer.SerializeToElement(artistName);
            globalArray.Add(globalDislikeElement);
        }
        else
        {
            // if the artist is in the global exclusion list, then return error, for ui to check later.
            // if (globalArray.Any(artist => artist!.GetValue<string>() == artistName))
            // {
            //     Console.WriteLine("You cannot have an artist excluded globally and locally. Global takes priority.");
            //     return;
            // }

            // if the artist is in a local exclusion list already, remove it and re-add it with the locations specified
            if (localArray.Any(artist => artist?["Name"]?.GetValue<string>() == artistName))
            {
                var itemToRemove =
                    localArray.FirstOrDefault(node => node?["Name"]?.GetValue<string>() == artistName);
                localArray.Remove(itemToRemove);
            }

            // instantiate the LocalDislike object so we can serialise it
            var dislikedArtist = new LocalDislike(artistName, location);

            // serialise the LocalDislike object into JSON and add it to the JSON array
            var localDislikeNode = JsonSerializer.SerializeToNode(dislikedArtist)!;
            localArray.Add(localDislikeNode);
        }

        // write the json back to the file
        var localUpdatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, localUpdatedJson);
    }

    /// <summary>
    /// Function to obtain recommendations given Artist object.
    /// </summary>
    /// <param name="artistInput">Artist object where recommendations is empty.</param>
    /// <param name="collectionName">Name of the collection (if applicable), used for local dislikes.</param>
    /// <returns>Full Artist object, containing recommendations.</returns>
    public static async Task<Artist> GetSimilarFromArtist(Artist artistInput, string collectionName = "")
    {
        var artistName = artistInput.Name;

        // read the file into a jsonObject (node) and extract the global dislikes array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var dislikedNode = rootObject["disliked"]!;
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();
        var collectionArray = rootObject["collections"]!.AsArray();

        var presentWorkingCollection = collectionArray
            .FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName)?.AsObject();
        var collectionMemory = presentWorkingCollection.Deserialize<Collection>();

        var currentArtists = collectionMemory!.Artists;

        List<Recommendation> tempRecommendations = new List<Recommendation>();

        // set up parameters for the http request to the artist.search endpoint
        var parameters = new Dictionary<string, string>
        {
            { "method", "artist.getSimilar" },
            { "artist", artistName },
            { "limit", "50" },
            { "api_key", Configuration["LASTFM_API_KEY"] ?? string.Empty },
        };

        // encode the parameters into url encoding and append to the url, alongside &format=json to obtain the response in json
        using var content = new FormUrlEncodedContent(parameters);
        var query = await content.ReadAsStringAsync();

        var url = $"https://ws.audioscrobbler.com/2.0/?{query}&format=json";

        // make the request to the url and get raw response text
        var response = await Httpclient.GetAsync(url);
        var responseTextJson = await response.Content.ReadAsStringAsync();

        // parse raw response text into a json document in order to manipulate it
        using var doc = JsonDocument.Parse(responseTextJson);

        // get the JsonElement array of the contents of the required property "artist"
        var artistArray = doc.RootElement
            .GetProperty("similarartists")
            .GetProperty("artist");

        // for every artist in the JsonElement array, extract the name, mbid and score
        foreach (JsonElement artist in artistArray.EnumerateArray())
        {
            var name = artist.GetProperty("name").GetString() ?? string.Empty;

            // if the array of global dislikes contains the name of the artist, do not add the artist to the recommendations
            if (globalArray.Any(item => item?.GetValue<string>() == name))
            {
                continue;
            }

            // if there is a collection associated with the request
            if (collectionName != string.Empty)
            {
                // check if the recommendation is disallowed ANYWHERE locally
                var checkForDisallow = localArray.FirstOrDefault(node =>
                    node?["Name"]?.GetValue<string>() == name);
                var disallowLocations = new JsonArray();

                // if it is disallowed somewhere, check if it's disallowed in this collection
                if (checkForDisallow != null)
                {
                    disallowLocations = checkForDisallow["Locations"]!.AsArray();
                }

                // if it is disallowed in this location, do not add the artist to the recommendations
                if (checkForDisallow != null && disallowLocations.Any(node => node?.GetValue<string>() == collectionName))
                {
                    continue;
                }

                // if the result is any of the artists in the collection, do not add the artist to the recommendations
                if (currentArtists.Any(node =>
                        node.Name == name))
                {
                    continue;
                }
            }

            var mbid = string.Empty;
            if (artist.TryGetProperty("mbid", out JsonElement mbidElement) &&
                mbidElement.ValueKind != JsonValueKind.Null)
            {
                mbid = mbidElement.GetString();
            }

            var match = Convert.ToDouble(artist.GetProperty("match").GetString());

            // add each recommendation to the recommendations section of the Artist
            tempRecommendations.Add(new Recommendation(name, mbid, match));
        }

        artistInput.Recommendations.AddRange(tempRecommendations.Take(12));

        // return the Artist object. Can be saved or manipulated once returned.
        return artistInput;
    }

    /// <summary>
    /// Accumulate cached recommendations from each artist and normalise into a 0-100 score.
    /// Runs automatically upon AddToCollection() or RemoveFromCollection().
    /// </summary>
    /// <param name="collectionName">Name of collection focussed.</param>
    /// <param name="maxResults">Maximum number of results to return.</param>
    private static async void GetSimilarFromCollection(string collectionName, int maxResults)
    {
        // read the file into a jsonObject (node) and extract the "collections: []" section's array and local dislikes array
        var jsonString = await File.ReadAllTextAsync(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var collectionArray = rootObject["collections"]!.AsArray();

        // get the object of the collection with the desired name, and deserialise the collection into a Collection object in memory
        var presentWorkingCollection = collectionArray
            .FirstOrDefault(node => node?["Name"]?.GetValue<string>() == collectionName)?.AsObject();
        var collectionMemory = presentWorkingCollection.Deserialize<Collection>();

        if (presentWorkingCollection == null)
        {
            return;
        }

        var presentWorkingCollectionRecommendations = presentWorkingCollection["Recommendations"]!.AsArray();

        // clear all outdated recommendations from the recommendations section
        presentWorkingCollectionRecommendations.Clear();

        // get all artists currently in the collection
        var currentArtists = collectionMemory!.Artists;

        // get all cached recommendations
        var cachedRecommendations = new List<Recommendation>();

        // add all recommendations to cachedRecommendations
        foreach (var artist in currentArtists)
        {
            cachedRecommendations.AddRange(artist.Recommendations);
        }

        for (int recNumber = 0; recNumber < cachedRecommendations.Count; recNumber++)
        {
            if (currentArtists.Any(node =>
                    node.Name == cachedRecommendations[recNumber].Name))
            {
                cachedRecommendations[recNumber] = new Recommendation(string.Empty, string.Empty, 0);
            }
        }

        cachedRecommendations.RemoveAll(item => item.Name == string.Empty);

        // group every occurence that has the same Name and Mbid into one, summing the scores
        // and dividing the sum by the # of occurrences (conditional mean), then applying the sigmoid curve
        var normalisedRecommendations = cachedRecommendations
            .GroupBy(x => new { x.Name, x.Mbid })
            .Select(g =>
                new Recommendation(g.Key.Name, g.Key.Mbid, Sigmoid(g.Sum(x => x.Score) / g.Count())))
            .OrderByDescending(x => x.Score)
            .ToList();

        // add the recommendations to the recommendations section
        for (var count = 0; count < normalisedRecommendations.Count; count++)
        {
            if (count >= maxResults)
            {
                break;
            }

            presentWorkingCollectionRecommendations.Add(JsonSerializer.SerializeToNode(
                normalisedRecommendations[count]));
        }

        // write the json back to the file
        var updatedJson = rootObject.ToJsonString(Options);
        await File.WriteAllTextAsync(FilePath, updatedJson);
        return;

        // sigmoid function implementation
        double Sigmoid(double rawScore) => Math.Round(100 / (1 + Math.Exp(-5 * (rawScore - 0.3))));
    }

    /// <summary>
    /// Procedure to remove an artist from the disliked section.
    /// </summary>
    /// <param name="global">Boolean value, true: remove from global section, false: remove from local section.</param>
    /// <param name="artistName">Name of the artist to remove.</param>
    public static void UnDislike(bool global, string artistName)
    {
        // read the file into a jsonObject (node) and extract the "disliked: []" section's node
        var jsonString = File.ReadAllText(FilePath);
        var rootObject = JsonNode.Parse(jsonString)!.AsObject();
        var dislikedNode = rootObject["disliked"]!;

        // extract the global and local array from the disliked node
        var globalArray = dislikedNode["global"]!.AsArray();
        var localArray = dislikedNode["local"]!.AsArray();

        if (global)
        {
            // locate the node of the item for removal
            var itemToRemove = globalArray.FirstOrDefault(node => node!.GetValue<string>() == artistName);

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
        var updatedJson = rootObject.ToJsonString(Options);
        File.WriteAllText(FilePath, updatedJson);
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

                    await Search(artistName);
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
                    await Save(artistToSave);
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

                    AddToCollection(collectionName, artistInstance);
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

                    RemoveFromCollection(collectionName, artistName);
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

                    artistInput = await GetSimilarFromArtist(artistInput);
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

                    Dislike(false, artistName, localDislikeLocations);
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
                        continue;
                    }

                    UnDislike(false, artistName);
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