using System.Windows;
using Vetrino.Core;
using Vetrino.Core.Localization;

namespace Vetrino.App;

/// <summary>
/// Main application window.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = Text.Format(TextKeys.MainWindowTitle, AppInfo.Version);
    }
}
