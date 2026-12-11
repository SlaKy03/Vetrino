using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vetrino.Screenshots;

/// <summary>
/// Draws the icon at the sizes Windows uses, at the real pixel size: first row the images stored in the
/// .ico file as Windows decodes them, second row the vector logo used inside the window, on a light and a
/// dark background.
/// </summary>
internal static class IconSheet
{
    private static readonly int[] Sizes = [16, 24, 32, 48, 64, 128, 256];

    private static readonly Uri IconUri = new("pack://application:,,,/Vetrino;component/Assets/Vetrino.ico");

    public static void Save(string path)
    {
        var frames = BitmapDecoder.Create(IconUri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        var logo = (ImageSource)Application.Current.FindResource("AppLogo");

        var sheet = new Grid();
        sheet.ColumnDefinitions.Add(new ColumnDefinition());
        sheet.ColumnDefinitions.Add(new ColumnDefinition());
        AddHalf(sheet, 0, Color.FromRgb(0xEF, 0xF1, 0xF5), frames, logo);
        AddHalf(sheet, 1, Color.FromRgb(0x1E, 0x1E, 0x2E), frames, logo);

        sheet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        sheet.Arrange(new Rect(sheet.DesiredSize));
        sheet.UpdateLayout();

        var width = (int)Math.Ceiling(sheet.ActualWidth);
        var height = (int)Math.Ceiling(sheet.ActualHeight);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(sheet);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Saved {path} ({width}x{height})");
    }

    private static void AddHalf(Grid sheet, int column, Color background, IList<BitmapFrame> frames, ImageSource logo)
    {
        var rows = new StackPanel { Margin = new Thickness(24) };
        rows.Children.Add(Row(Sizes.Select(size => CreateImage(frames.First(f => f.PixelWidth == size), size))));
        rows.Children.Add(Row(Sizes.Select(size => CreateImage(logo, size))));

        var half = new Border { Background = new SolidColorBrush(background), Child = rows };
        Grid.SetColumn(half, column);
        sheet.Children.Add(half);
    }

    private static StackPanel Row(IEnumerable<Image> images)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 24) };
        foreach (var image in images)
        {
            row.Children.Add(image);
        }

        return row;
    }

    private static Image CreateImage(ImageSource source, int size)
    {
        var image = new Image
        {
            Source = source,
            Width = size,
            Height = size,
            Margin = new Thickness(0, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Bottom,
            SnapsToDevicePixels = true,
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }
}
