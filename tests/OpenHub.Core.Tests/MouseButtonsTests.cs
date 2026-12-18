using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
namespace OpenHub.Core.Tests;

public class MouseButtonsTests
{
    readonly MouseButtons buttons = new(255, 13);
    static HidppMessage Packet(int value) => new(17, 255, 13, 0, [(byte)(value >> 8), (byte)value]);

    [Theory]
    [InlineData(7, "G8 · Front")]
    [InlineData(6, "G7 · Rear")]
    [InlineData(8, "G9 · Centre")]
    [InlineData(10, "Tilt left")]
    [InlineData(9, "Tilt right")]
    [InlineData(3, "G4 · Back")]
    [InlineData(4, "G5 · Forward")]
    [InlineData(5, "G6 · Sniper")]
    public void IdentifyPhysicalButton(int bit, string label)
    {
        var down = Assert.Single(buttons.Decode(Packet(1 << bit)));
        Assert.True(down.Down);
        Assert.Equal(label, MouseButtons.Label($"G502 bit {down.Number - 1}"));
        Assert.Equal(down with { Down = false }, Assert.Single(buttons.Decode(Packet(0))));
    }

    [Fact]
    public void SimultaneousAndHeld()
    {
        Assert.Equal([new ButtonChange(1, true), new(11, true)], buttons.Decode(Packet(1025)));
        Assert.Empty(buttons.Decode(Packet(1025)));
        Assert.Equal([new ButtonChange(1, false), new(6, true)], buttons.Decode(Packet(1056)));
        Assert.Equal([new ButtonChange(6, false), new(11, false)], buttons.Reset());
        Assert.Empty(buttons.Reset());
    }

    [Fact]
    public void IgnoreRepliesAndUnrelatedNotifications()
    {
        Assert.Empty(buttons.Decode(Packet(1) with { FunctionSwId = 8 }));
        Assert.Empty(buttons.Decode(Packet(1) with { FeatureIndex = 1 }));
        Assert.Empty(buttons.Decode(Packet(1) with { DeviceIndex = 1 }));
        Assert.Empty(buttons.Decode(Packet(1) with { Params = [] }));
        Assert.Empty(buttons.Decode(Packet(0x8001)));
        Assert.Single(buttons.Decode(Packet(1)));
    }
}
