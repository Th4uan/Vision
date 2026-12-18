using System.Text;

using Vision.Protocol.Session;

namespace Vision.Protocol.Tests;

public sealed class RemoteMessagesTests
{
    [Fact]
    public void RemoteState_RoundTrips()
    {
        var state = new RemoteState([new RemoteEffect("blink", "Instant Transmission"), new RemoteEffect("snap", "Snap")], "snap", false, true, false, true);

        var decoded = Messages.DecodeRemoteState(Messages.EncodeRemoteState(state));

        Assert.NotNull(decoded);
        Assert.Equal(["blink", "snap"], decoded.Effects.Select(e => e.Id));
        Assert.Equal("Snap", decoded.Effects[1].Name);
        Assert.Equal("snap", decoded.Selected);
        Assert.True(decoded.Ready);
        Assert.False(decoded.Random);
        Assert.False(decoded.Busy);
        Assert.True(decoded.Hidden);
    }

    [Fact]
    public void RemoteCommand_RoundTrips()
    {
        var decoded = Messages.DecodeRemoteCommand(Messages.EncodeRemoteCommand(new RemoteCommand(RemoteActions.Select, "portal")));

        Assert.NotNull(decoded);
        Assert.Equal(RemoteActions.Select, decoded.Action);
        Assert.Equal("portal", decoded.Effect);
    }

    [Fact]
    public void Garbage_IsIgnored()
    {
        var garbage = Encoding.UTF8.GetBytes("not json");

        Assert.Null(Messages.DecodeRemoteState(garbage));
        Assert.Null(Messages.DecodeRemoteCommand(garbage));
    }

    [Fact]
    public void NewMessageTypes_KeepTheOldNumbers()
    {
        Assert.Equal(1, (int)MessageType.PairingKey);
        Assert.Equal(2, (int)MessageType.Frame);
        Assert.Equal(3, (int)MessageType.PhoneStatus);
        Assert.Equal(4, (int)MessageType.RemoteState);
        Assert.Equal(5, (int)MessageType.RemoteCommand);
        Assert.Equal(2, Handshake.Version);
    }
}
