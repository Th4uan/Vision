using Vision.Desktop.Core.Effects.Teleport.Styles;

namespace Vision.Desktop.Core.Effects.Teleport;

public interface IColoredTeleportStyle : ITeleportStyle
{
    IReadOnlyList<BeamColor> Colors { get; }

    BeamColor Color { get; set; }

    string ColorTitleKey { get; }
}
