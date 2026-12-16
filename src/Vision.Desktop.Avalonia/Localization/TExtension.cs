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

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = LocSource.Instance, Mode = BindingMode.OneWay };
}
