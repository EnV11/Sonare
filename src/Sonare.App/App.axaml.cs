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
using Microsoft.Extensions.DependencyInjection;
using Sonare.Core;
using Sonare.Core.Models;

namespace Sonare.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }
    
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = new ServiceCollection();

            services.AddSingleton<ILiteDatabase>(sp => 
                DbManager.InitialiseDatabase());
            services.AddSingleton<RecommendationEngine>();
        
            services.AddTransient<MainWindowViewModel>();

            var serviceProvider = services.BuildServiceProvider();

            Task.Run(async () =>
            {
                var engine = serviceProvider.GetRequiredService<RecommendationEngine>();

                await engine.Execute();
            });
            
            desktop.MainWindow = new MainWindow
            {
                DataContext = serviceProvider.GetRequiredService<RecommendationEngine>(),
            };

            desktop.Exit += (s, e) => serviceProvider.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

}