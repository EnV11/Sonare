using LiteDB;
using Sonare.Core.Models;

namespace Sonare.Core;

/// <summary>
/// Class for managing the db.
/// </summary>
public static class DbManager
{
    /// <summary>
    /// Gets database path.
    /// </summary>
    public static string DbPath => GetDatabasePath();

    private static string GetDatabasePath()
    {
        var localDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDir = Path.Combine(localDataPath, "Sonare");
        Directory.CreateDirectory(appDir);
        return Path.Combine(appDir, "data.db");
    }

    /// <summary>
    /// Initialise database if doesnt exist and get object.
    /// </summary>
    /// <returns>Database object.</returns>
    public static ILiteDatabase InitialiseDatabase()
    {
        var path = DbPath;

        try
        {
            var db = new LiteDatabase(path);

            var saved = db.GetCollection<Artist>("saved");
            saved.EnsureIndex(x => x.Name, unique: true);

            var collections = db.GetCollection<Collection>("collections");
            collections.EnsureIndex(x => x.Name, unique: true);

            var globalDislikes = db.GetCollection<GlobalDislike>("globalDislikes");
            globalDislikes.EnsureIndex(x => x.Name, unique: true);

            var localDislikes = db.GetCollection<LocalDislike>("localDislikes");
            localDislikes.EnsureIndex(x => x.Name, unique: true);

            return db;
        }
        catch (LiteException ex)
        {
            Console.WriteLine($"Database error: {ex.Message}");

            if (File.Exists(path))
            {
                var appDir = Path.GetDirectoryName(path)!;
                var backupPath = Path.Combine(appDir, $"corrupted_data_{DateTime.Now:yyyyMMdd_HHmmss}.db");

                File.Move(path, backupPath);
                Console.WriteLine($"1. File moved to {backupPath}");
                Console.WriteLine("2. Display warning to user");
                Console.WriteLine("3. Create a fresh data.db file");
            }

            return InitialiseDatabase();
        }
    }
}