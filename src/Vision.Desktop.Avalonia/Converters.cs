using System.Globalization;

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Avalonia;

/// <summary>
/// Formats a localized format string (the first value) with the remaining values in the UI language.
/// </summary>
public sealed class LocalizedFormatConverter : IMultiValueConverter
{
    public static LocalizedFormatConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count == 0 || values[0] is not string format) return AvaloniaProperty.UnsetValue;
        var args = values.Skip(1).ToArray();
        return args.Contains(AvaloniaProperty.UnsetValue) ? AvaloniaProperty.UnsetValue : string.Format(Loc.Culture, format, args);
    }
}

public sealed class ImageBytesConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes || bytes.Length == 0) return null;
        using var stream = new MemoryStream(bytes);
        return new Bitmap(stream);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class StyleIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string id) return null;
        var key = "IconStyle_" + id;
        if (Application.Current is { } app &&
            app.TryGetResource(key, app.ActualThemeVariant, out var resource))
            return resource as Geometry;
        return null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BoolToBrushConverter : IValueConverter
{
    public Color TrueColor { get; set; } = Colors.Transparent;
    public Color FalseColor { get; set; } = Colors.Transparent;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        new SolidColorBrush(value is true ? TrueColor : FalseColor);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
