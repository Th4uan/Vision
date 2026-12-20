using Vision.Desktop.Core.Effects.Teleport.Crows;
using Vision.Desktop.Core.Effects.Teleport.Styles;

namespace Vision.Desktop.Core.Effects.Teleport;

public static class TeleportStyleCatalog
{
    public static IReadOnlyList<ITeleportStyle> CreateAll() =>
    [
        new BlinkTeleportStyle(),
        new CrowTeleportStyle(new ProceduralCrowSprites()),
        new LightBeamTeleportStyle(),
        new SubstitutionTeleportStyle(),
        new VortexTeleportStyle(),
        new WindUpTeleportStyle(),
        new SmokeBurstTeleportStyle(),
        new FlashTeleportStyle(),
        new PortalTeleportStyle(),
        new LeafSwirlTeleportStyle(),
        new ApparitionTeleportStyle(),
        new LightningTeleportStyle(),
        new SpeedTeleportStyle(),
        new DigitalRainTeleportStyle(),
        new SnapTeleportStyle(),
        new SandTeleportStyle(),
        new GlitchTeleportStyle(),
        new HologramTeleportStyle(),
        new QuantumBeamTeleportStyle(),
        new ClonesTeleportStyle(),
        new RinneganTeleportStyle(() => EyeLocator.TryCreate(AppPaths.FaceModel)),
        new IzanagiTeleportStyle(),
    ];
}
