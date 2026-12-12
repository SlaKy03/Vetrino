using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Safety.Logging;

namespace Vetrino.App.Views;

/// <summary>
/// Lets the user pick which deleted files and folders to put back, from those the log records with a zip backup.
/// It only chooses: the restore itself runs as a plan, with the usual simulation, confirmation and log.
/// </summary>
internal sealed class RestoreWindow : Window
{
    private readonly DataGrid _grid;
    private readonly Button _restore;

    private RestoreWindow(IReadOnlyList<RestorableItem> items)
    {
        Title = Text.Get(TextKeys.ActivityRestoreTitle);
        Width = 760;
        Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "WindowBrush");

        var rows = items.Select(i => new Row(
            i,
            i.Time.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            i.Target,
            File.Exists(i.ZipPath) ? Path.GetFileName(i.ZipPath) : Text.Get(TextKeys.CliRestoreBackupGone))).ToList();

        _grid = new DataGrid
        {
            ItemsSource = rows,
            IsReadOnly = true,
            AutoGenerateColumns = false,
            SelectionMode = DataGridSelectionMode.Extended,
            Style = (Style)Application.Current.FindResource("TableGrid"),
        };
        AutomationProperties(_grid, Text.Get(TextKeys.ActivityRestoreTitle));
        _grid.Columns.Add(Column(TextKeys.ActivityRestoreColWhen, nameof(Row.When), 130));
        _grid.Columns.Add(Column(TextKeys.ActivityRestoreColItem, nameof(Row.Item), 400));
        _grid.Columns.Add(Column(TextKeys.ActivityRestoreColBackup, nameof(Row.Backup), 180));
        _grid.SelectionChanged += (_, _) => _restore!.IsEnabled = Chosen().Count > 0;

        _restore = new Button
        {
            Content = Text.Get(TextKeys.ActivityRestoreSelected),
            Style = (Style)Application.Current.FindResource("PrimaryButton"),
            IsEnabled = false,
            IsDefault = true,
            Margin = new Thickness(0, 0, 8, 0),
        };
        _restore.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = Text.Get(TextKeys.ConfirmCancel), IsCancel = true };

        var hint = new TextBlock
        {
            Text = Text.Get(TextKeys.ActivityRestoreHint),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.FindResource("MutedText"),
            Margin = new Thickness(0, 0, 0, 10),
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_restore);
        buttons.Children.Add(cancel);

        var layout = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(hint);
        layout.Children.Add(buttons);
        layout.Children.Add(_grid);
        Content = layout;
    }

    /// <summary>Shows the list and returns what was chosen; empty when the window was closed.</summary>
    public static IReadOnlyList<RestorableItem> Pick(Window? owner, IReadOnlyList<RestorableItem> items)
    {
        var window = new RestoreWindow(items) { Owner = owner };
        return window.ShowDialog() == true ? window.Chosen() : [];
    }

    private List<RestorableItem> Chosen() => [.. _grid.SelectedItems.OfType<Row>().Select(r => r.Source)];

    private static DataGridTextColumn Column(string headerKey, string path, double width) => new()
    {
        Header = Text.Get(headerKey),
        Binding = new System.Windows.Data.Binding(path),
        Width = new DataGridLength(width),
        ElementStyle = (Style)Application.Current.FindResource("WrapCell"),
    };

    private static void AutomationProperties(UIElement element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    private sealed record Row(RestorableItem Source, string When, string Item, string Backup);
}
