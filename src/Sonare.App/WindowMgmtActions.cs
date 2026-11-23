using System.Text.Json.Nodes;
using Photino.Blazor;
using Photino.NET;

namespace Sonare.App;

public class WindowMgmtActions
{
    private readonly PhotinoWindow _window;

    public WindowMgmtActions(PhotinoWindow window)
    {
        _window = window;
    }

    public void Minimise()
    {
        var localDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDir = Path.Combine(localDataPath, "Sonare");
        if (JsonNode.Parse(File.ReadAllText(Path.Combine(appDir, "config.json")))!["MinimiseMethod"]!.ToString() ==
            "MinBar")
        {
            _window.Minimized = true;
            return;
        }
        #if WINDOWS
            var tray = new System.Windows.Forms.NotifyIcon();
            tray.DoubleClick += (s, e) => _window.Show();
		#elif MAC
		#else
        #endif
    }
    
    public void Maximise()
    {
        _window.Maximized ^= true;
    }
    
    public void Close()
    {
        _window.Close();
    }
}