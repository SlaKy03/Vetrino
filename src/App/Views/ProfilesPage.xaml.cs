using System.Windows;
using System.Windows.Controls;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Profiles;
using Vetrino.Core.Repairs;

namespace Vetrino.App.Views;

/// <summary>
/// User profiles page: the Windows profiles of this PC with the size of each folder and when it was last
/// used, in one table. It only reads; nothing is changed or deleted. Reading and measuring run on a worker thread.
/// </summary>
public partial class ProfilesPage : UserControl
{
    private readonly bool _administrator = RepairEnvironment.FromSystem().IsAdministrator;
    private bool _busy;

    public ProfilesPage()
    {
        InitializeComponent();
        AdminBanner.Visibility = _administrator ? Visibility.Collapsed : Visibility.Visible;
        Result.ShowEmpty(Text.Get(TextKeys.ProfilesEmpty));
    }

    internal void Attach(SessionState session)
    {
        // Nothing from this page goes into the report or the session: it has no changes to record.
    }

    private async void OnReadClick(object? sender, EventArgs e) => await ReadAsync();

    /// <summary>Reads the profiles in the background. Also used by F5.</summary>
    internal async Task ReadAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true);
        StatusText.Text = string.Empty;
        Result.ShowLoading(Text.Get(TextKeys.ProfilesLoading));

        try
        {
            var list = await Task.Run(() => ProfileReader.CreateDefault().Read());
            ShowList(list);
        }
        catch (Exception ex)
        {
            Result.ShowError(Text.Format(TextKeys.ProfilesFailed, ex.Message));
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>Draws a list that was read. Also used by the screenshots, with a list made up for them.</summary>
    internal void ShowList(ProfileList list)
    {
        var rows = ProfileRow.Build(list);
        var elements = new List<UIElement>();
        foreach (var problem in list.Problems)
        {
            elements.Add(new TextBlock { Text = problem, Style = Res("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });
        }

        if (rows.Count == 0)
        {
            if (elements.Count == 0)
            {
                Result.ShowEmpty(Text.Get(TextKeys.ProfilesNone));
                StatusText.Text = string.Empty;
                return;
            }
        }
        else
        {
            elements.Add(Table(rows));
        }

        Result.ShowElements(elements);
        var hidden = list.Profiles.Count - list.Users.Count;
        var summary = Text.Format(TextKeys.ProfilesDone, rows.Count, ByteSize.Format(list.TotalBytes));
        StatusText.Text = hidden > 0 ? $"{summary} {Text.Format(TextKeys.ProfilesServiceHidden, hidden)}" : summary;
    }

    private static DataGrid Table(IReadOnlyList<ProfileRow> rows)
    {
        var grid = new DataGrid
        {
            Style = Res("TableGrid"),
            ItemsSource = rows,
            IsReadOnly = true,
        };

        void Column(string header, string path, string? sortPath = null, double width = 0)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new System.Windows.Data.Binding(path),
                SortMemberPath = sortPath ?? path,
                Width = width > 0 ? new DataGridLength(width) : DataGridLength.Auto,
                ElementStyle = (Style)Application.Current.FindResource("WrapCell"),
            });
        }

        Column(Text.Get(TextKeys.ProfilesColAccount), nameof(ProfileRow.Account), width: 160);
        Column(Text.Get(TextKeys.ProfilesColFolder), nameof(ProfileRow.Folder), width: 210);
        Column(Text.Get(TextKeys.ProfilesColSize), nameof(ProfileRow.SizeText), nameof(ProfileRow.SizeSort), 96);
        Column(Text.Get(TextKeys.ProfilesColLastUsed), nameof(ProfileRow.LastUsedText), nameof(ProfileRow.LastUsedSort), 130);
        Column(Text.Get(TextKeys.ProfilesColStatus), nameof(ProfileRow.Status), width: 150);

        // The page scrolls, not the table: pass the mouse wheel on to the scroll viewer around it.
        grid.PreviewMouseWheel += (_, e) =>
        {
            if (!e.Handled && grid.Parent is UIElement parent)
            {
                e.Handled = true;
                parent.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                {
                    RoutedEvent = UIElement.MouseWheelEvent,
                    Source = grid,
                });
            }
        };

        return grid;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ReadButton.IsEnabled = !busy;
        RestartButton.IsEnabled = !busy;
    }

    private void OnRestartClick(object sender, RoutedEventArgs e)
    {
        if (Elevation.RestartAsAdministrator() is { } problem)
        {
            StatusText.Text = Text.Format(TextKeys.RepairsRestartFailed, problem);
        }
    }

    private static Style Res(string key) => (Style)Application.Current.FindResource(key);
}
