using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using System.Linq;
using Avalonia.Markup.Xaml;
using Sonare.App.ViewModels;
using Sonare.App.Views;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Sonare.Core;

namespace Sonare.App;

public partial class App : Application
{
    public override void Initialize()
    {
        // get path to local app data directory depending on filesystem and OS (~/.local/share)
        var localDataPath =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        
        // path to directory in ~/.local/share named Sonare (~/.local/share/Sonare)
        var appDir = Path.Combine(localDataPath, "Sonare");
        
        // path to data.json file within the Sonare dir (~/.local/share/Sonare/data.json)
        var filePath = Path.Combine(appDir, "data.json");
        
        // create the directory at "appDir" if it doesn't exist, if it does => do nothing (~/.local/share/Sonare)
        Directory.CreateDirectory(appDir);
        
        #pragma warning disable S125
        /* if the file doesn't exist, create it with the base template:
        {
            "saved": [],
            "collections": [],
            "disliked": {
                "local": [],
                "global": []
            }
        }
        */
        if (!File.Exists(filePath))
        {
            File.WriteAllText(filePath,
                "{\n\t\"saved\": [],\n\t\"collections\": [],\n\t\"disliked\": {\n \t\t\"local\": [],\n\t\t\"global\": []\n\t}\n}");
        }
        #pragma warning restore S125
        
        //validate if json file is not corrupted
        try
        {
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(filePath)));
        }
        catch (Exception ex)
        {
            // corrupted file
            File.Move(filePath, Path.Combine(appDir, "corrupted_data.json"));
            File.WriteAllText(filePath,
                "{\n\t\"saved\": [],\n\t\"collections\": [],\n\t\"disliked\": {\n \t\t\"local\": [],\n\t\t\"global\": []\n\t}\n}");
            Console.WriteLine("Corrupted file, temporary code pre-ui implementation:\n\t1. File moved to Localappdata/Sonare/corrupted_data.json\n\t2.Display warning\n\t3. new template file created");
        }
        
        
        AvaloniaXamlLoader.Load(this);
        
        //RecommendationEngine.Search("artist1");
        //RecommendationEngine.Save(new Artist("artist1", "abcd"));
        //RecommendationEngine.UnSave(new Artist("artist1"));
        //RecommendationEngine.CreateCollection("collectionA");
        //RecommendationEngine.RenameCollection("collectionA", "collection1");
        //RecommendationEngine.DeleteCollection("collection1");
        //RecommendationEngine.AddToCollection("collection1", new Artist("artist1", "abcd"));
        //RecommendationEngine.RemoveFromCollection("collection1", new Artist("artist1", "abcd"));
        //RecommendationEngine.Dislike(true, "artist1"); [global]
        //                          / (false, "artist1", new List<string>{"location1", "location2", ...}); [local]
        //RecommendationEngine.GetSimilarFromArtist(new Artist("artist1", "abcd"));
        //RecommendationEngine.GetSimilarFromCollection("collection1", 50);
        //RecommendationEngine.UnDislike(true, "artist1"); [global]
        //                          / (false, "artist1"); [local]
        Task.Run(async () =>
        {
            try
            {
                RecommendationEngine.Execute();
            }
            catch (Exception e)
            {
                Console.WriteLine($"Background task failed: {e.Message}");
            }
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}