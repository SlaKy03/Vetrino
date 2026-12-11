using System.Windows;
using Vetrino.App.Accessibility;
using Vetrino.App.Theming;
using Vetrino.Core.Settings;

namespace Vetrino.App;

/// <summary>
/// Application entry point.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // The palette is chosen before the first window is created.
        ThemeManager.Initialize();
        LiveRegions.Register();
        Elevation.Current = LaunchOptions.Parse(e.Args);
        base.OnStartup(e);
    }
}
