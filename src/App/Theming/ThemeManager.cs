using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Vetrino.Core.Settings;

namespace Vetrino.App.Theming;

/// <summary>
/// Applies the light or dark palette to the running application. In <see cref="ThemeChoice.System"/>
/// it follows the Windows setting, also while the app is open.
/// </summary>
internal static class ThemeManager
{
    private const int PaletteIndex = 0;
    private const int ImmersiveDarkModeAttribute = 20;

    private static bool _dark;

    public static ThemeChoice Mode { get; private set; } = ThemeChoice.System;

    public static bool IsDark => _dark;

    /// <summary>Raised after the palette changed.</summary>
    public static event EventHandler? Changed;

    public static void Initialize()
    {
        Mode = ThemeSetting.Load();
        Apply();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public static void SetMode(ThemeChoice mode)
    {
        Mode = mode;
        ThemeSetting.Save(mode);
        Apply();
    }

    /// <summary>Gives the title bar of a window the same light or dark look as its content.</summary>
    public static void StyleTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var value = _dark ? 1 : 0;
        // Fails quietly on Windows versions without dark title bars.
        _ = DwmSetWindowAttribute(handle, ImmersiveDarkModeAttribute, ref value, sizeof(int));
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (Mode == ThemeChoice.System && e.Category == UserPreferenceCategory.General)
        {
            Application.Current?.Dispatcher.Invoke(Apply);
        }
    }

    private static void Apply()
    {
        var dark = Mode switch
        {
            ThemeChoice.Dark => true,
            ThemeChoice.Light => false,
            _ => WindowsPrefersDark(),
        };

        var palette = new ResourceDictionary
        {
            Source = new Uri($"/Vetrino;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };

        _dark = dark;
        Application.Current.Resources.MergedDictionaries[PaletteIndex] = palette;
        foreach (Window window in Application.Current.Windows)
        {
            StyleTitleBar(window);
        }

        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static bool WindowsPrefersDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
