using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Avalonia.Localization;

public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key) => Key = key;

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => CreateBinding(Key);

    /// <summary>A binding to the localized text of <paramref name="key"/> that follows language changes.</summary>
    public static Binding CreateBinding(string key) =>
        new($"[{key}]") { Source = LocSource.Instance, Mode = BindingMode.OneWay };
}
