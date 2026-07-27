using Sonare.Core;

namespace Sonare.App.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly RecommendationEngine _recommendationEngine;

    public MainWindowViewModel(RecommendationEngine recommendationEngine)
    {
        _recommendationEngine = recommendationEngine;
    }
    
    // example of recommendation thingy
    /*
    public async Task OnSaveClicked() {
        await _recommendationService.SaveAsync(new Artist(artistName, "abcd");
    }
    */
    
    // example of binding
    // public string Greeting { get; } = "Welcome to Avalonia!";
}
