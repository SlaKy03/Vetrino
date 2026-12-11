using System.Buffers.Binary;
using System.Xml.Linq;

namespace Vetrino.Core.Tests;

/// <summary>Guards the icon files: a damaged .ico would stop the app projects from building.</summary>
public class AppIconTests
{
    private static readonly int[] ExpectedSizes = [16, 24, 32, 48, 64, 128, 256];

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static string AssetPath(string fileName)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "assets", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"assets/{fileName} was not found above the test folder.");
    }

    [Fact]
    public void Icon_HasEverySizeWindowsUses()
    {
        var data = File.ReadAllBytes(AssetPath("vetrino.ico"));

        Assert.True(data.Length > 6);
        Assert.Equal(0, (int)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0))); // reserved
        Assert.Equal(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2))); // type: icon

        var count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4));
        var sizes = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var entry = 6 + (16 * i);
            var width = data[entry] == 0 ? 256 : data[entry];
            var height = data[entry + 1] == 0 ? 256 : data[entry + 1];
            Assert.Equal(width, height);
            sizes.Add(width);

            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entry + 8));
            var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(entry + 12));
            Assert.True(
                offset >= 6 + (16 * count) && length > 0 && offset + length <= data.Length,
                $"The {width} px image lies outside the file.");

            var image = data.AsSpan(offset, length);
            if (image.StartsWith<byte>(PngSignature))
            {
                continue;
            }

            // Not a PNG: a classic bitmap with its header, as tall as the pixels plus the mask.
            Assert.Equal(40, (int)BinaryPrimitives.ReadUInt32LittleEndian(image));
            Assert.Equal(width, BinaryPrimitives.ReadInt32LittleEndian(image[4..]));
            Assert.Equal(width * 2, BinaryPrimitives.ReadInt32LittleEndian(image[8..]));
            Assert.Equal(32, (int)BinaryPrimitives.ReadUInt16LittleEndian(image[14..]));
        }

        Assert.Equal(ExpectedSizes, sizes.Order().ToArray());
    }

    [Theory]
    [InlineData("vetrino.svg")]
    [InlineData("vetrino-small.svg")]
    public void Drawing_IsAWellFormedSquareSvg(string fileName)
    {
        var root = XDocument.Load(AssetPath(fileName)).Root;

        Assert.NotNull(root);
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal("0 0 256 256", (string?)root.Attribute("viewBox"));
    }
}
