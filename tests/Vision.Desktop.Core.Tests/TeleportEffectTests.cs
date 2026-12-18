using OpenCvSharp;

using Vision.Desktop.Core.Effects;
using Vision.Desktop.Core.Effects.Teleport;

namespace Vision.Desktop.Core.Tests;

public class TeleportEffectTests
{
    [Fact]
    public void RandomMode_AppearsWithTheSameEffectAndVanishesWithAnotherOne()
    {
        var styles = Enumerable.Range(0, 4).Select(i => new RecordingStyle("s" + i)).ToList();
        using var effect = new TeleportEffect(styles) { RandomMode = true };

        string? previous = null;
        for (int round = 0; round < 6; round++)
        {
            effect.Toggle();
            var vanish = styles.Single(s => s.LastBegin == false && s.Begins == s.Expected + 1);
            vanish.Expected = vanish.Begins;
            Finish(effect, TeleportEffect.State.Gone);

            effect.Toggle();
            Assert.Equal(true, vanish.LastBegin);
            vanish.Expected = vanish.Begins;
            Finish(effect, TeleportEffect.State.Visible);

            Assert.NotEqual(previous, vanish.Id);
            previous = vanish.Id;
        }
    }

    [Fact]
    public void WithoutRandomMode_UsesTheSelectedEffect()
    {
        var styles = Enumerable.Range(0, 3).Select(i => new RecordingStyle("s" + i)).ToList();
        using var effect = new TeleportEffect(styles) { Style = styles[2] };

        effect.Toggle();
        Finish(effect, TeleportEffect.State.Gone);
        effect.Toggle();
        Finish(effect, TeleportEffect.State.Visible);

        Assert.Equal(2, styles[2].Begins);
        Assert.Equal(0, styles[0].Begins + styles[1].Begins);
    }

    private static void Finish(TeleportEffect effect, TeleportEffect.State expected)
    {
        for (int i = 0; i < 50 && effect.Current != expected; i++)
        {
            Thread.Sleep(5);
            effect.Advance();
        }
        Assert.Equal(expected, effect.Current);
    }

    private sealed class RecordingStyle(string id) : ITeleportStyle
    {
        public int Begins { get; private set; }
        public int Expected { get; set; }
        public bool? LastBegin { get; private set; }

        public string Id => id;
        public string Name => id;
        public string Glyph => "";
        public double DurationSeconds => 0.001;

        public void Begin(bool appearing)
        {
            Begins++;
            LastBegin = appearing;
        }

        public void Transform(Mat person, Mat weights, in TeleportFrame frame)
        {
        }

        public void Overlay(Mat output, in TeleportFrame frame)
        {
        }

        public void Dispose()
        {
        }
    }
}
