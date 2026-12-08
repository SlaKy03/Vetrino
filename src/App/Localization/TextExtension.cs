using System.Windows.Markup;
using Vetrino.Core.Localization;

namespace Vetrino.App.Localization;

/// <summary>
/// XAML markup extension that shows a translated string by stable key,
/// for example <c>Text="{loc:Text MainWindow.Welcome}"</c>.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TextExtension : MarkupExtension
{
    public TextExtension()
    {
    }

    public TextExtension(string key)
    {
        Key = key;
    }

    /// <summary>Resource key, see <see cref="TextKeys"/>.</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => Text.Get(Key);
}
