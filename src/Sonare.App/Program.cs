using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using Photino.Blazor;
using Sonare.App;
using Sonare.Core;
using Sonare.Core.Models;

class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        var builder = PhotinoBlazorAppBuilder.CreateDefault(args);

        builder.Services.AddSingleton<ILiteDatabase>(DbManager.InitialiseDatabase());
        builder.Services.AddSingleton<RecommendationEngine>();
        builder.Services.AddSingleton<LocalizationService>();
        builder.Services.AddSingleton<WindowMgmtActions>();
        builder.Services.AddSingleton<ArtistNavState>();
        builder.Services.AddSingleton<SearchResultsCache>();

        builder.Services.AddLogging();
        
        var app = builder.Build();
        
        app.MainWindow
            .SetTitle("Sonare")
            .Center();

        app.RootComponents.Add(typeof(App), "#app");
        app.Run();
    }
}