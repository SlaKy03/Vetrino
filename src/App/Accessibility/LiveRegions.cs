using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Vetrino.App.Accessibility;

/// <summary>
/// Makes the texts marked with <c>AutomationProperties.LiveSetting</c> really announce themselves.
/// WPF does not raise the live region event when the text changes, so without this a screen reader
/// stays silent: every live text block is watched, and the event is raised when its text changes or
/// when it becomes visible.
/// </summary>
internal static class LiveRegions
{
    private static readonly DependencyPropertyDescriptor TextDescriptor =
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock))!;

    private static readonly ConditionalWeakTable<TextBlock, object> Watched = new();

    /// <summary>Starts watching. Call once, before the first window is created.</summary>
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.UnloadedEvent, new RoutedEventHandler(OnUnloaded));
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock text
            || AutomationProperties.GetLiveSetting(text) == AutomationLiveSetting.Off
            || !Watched.TryAdd(text, new object()))
        {
            return;
        }

        TextDescriptor.AddValueChanged(text, OnTextChanged);
        text.IsVisibleChanged += OnVisibleChanged;
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBlock text && Watched.Remove(text))
        {
            TextDescriptor.RemoveValueChanged(text, OnTextChanged);
            text.IsVisibleChanged -= OnVisibleChanged;
        }
    }

    private static void OnTextChanged(object? sender, EventArgs e) => Announce(sender as TextBlock);

    private static void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => Announce(sender as TextBlock);

    private static void Announce(TextBlock? text)
    {
        if (text is null
            || !text.IsVisible
            || string.IsNullOrWhiteSpace(text.Text)
            || !AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            return;
        }

        var peer = UIElementAutomationPeer.FromElement(text) ?? UIElementAutomationPeer.CreatePeerForElement(text);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
