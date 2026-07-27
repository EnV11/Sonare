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
using System.Threading.Tasks;
using LiteDB;
using Sonare.Core;
using Sonare.Core.Models;

namespace Sonare.App;

public partial class App : Application
{
    public override void Initialize()
    {
        DbManager.InitialiseDatabase();
        
        AvaloniaXamlLoader.Load(this);
        
        //RecommendationEngine.SearchAsync("artist1");
        //RecommendationEngine.SaveAsync(new Artist("artist1", "abcd"));
        //RecommendationEngine.Unsave(new Artist("artist1"));
        //RecommendationEngine.CreateCollection("collectionA");
        //RecommendationEngine.RenameCollection("collectionA", "collection1");
        //RecommendationEngine.DeleteCollection("collection1");
        //RecommendationEngine.AddToCollectionAsync("collection1", new Artist("artist1", "abcd"));
        //RecommendationEngine.RemoveFromCollectionAsync("collection1", new Artist("artist1", "abcd"));
        //RecommendationEngine.Dislike(true, "artist1"); [global]
        //                          / (false, "artist1", new List<string>{"location1", "location2", ...}); [local]
        //RecommendationEngine.GetSimilarFromArtistAsync(new Artist("artist1", "abcd"));
        //RecommendationEngine.GetSimilarFromCollectionAsync("collection1", 50);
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

    public static void InitialiseDb()
    {
        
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