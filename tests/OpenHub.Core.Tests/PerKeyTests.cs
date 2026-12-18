using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests;

public class PerKeyTests
{
    [Fact]
    public void Iso105FrameHasCorrectHeaders()
    {
        var colors = new KeyPaint("#FFFFFF", new() { [4] = "#010203" }).Frame(0);
        Assert.Equal(105, colors.Count);
        var packets = PerKeyLights.Pack(colors).ToArray();
        Assert.Equal(8, packets.Length);
        Assert.All(packets, p => Assert.Equal(60, p.Length));
        Assert.Equal(new byte[] { 0, 1, 0, 14, 4, 1, 2, 3 }, packets[0][..8]);
        Assert.Equal(7, packets[^1][3]);
        Assert.All(packets[^1][32..], x => Assert.Equal(0, x));
    }

    [Fact]
    public void WaveIsPeriodicAndPreservesOverrides()
    {
        var effect = new KeyPaint("#333333", new() { [4] = "#00AA00" }, true, 4000);
        Assert.Equal(effect.Frame(0), effect.Frame(4000));
        Assert.NotEqual(effect.Frame(0)[5], effect.Frame(1000)[5]);
        Assert.Equal(effect.Frame(0)[4], effect.Frame(1000)[4]);
        Assert.Throws<InvalidDataException>(() => new KeyPaint("#111111", new() { [0] = "#FFFFFF" }).Validate());
    }

    [Fact]
    public async Task SplitWritesAndCommit()
    {
        var io = new FakeHidppDevice();
        io.Override = r => new HidppMessage(17, 255, r.FeatureIndex, r.FunctionSwId, new byte[16]).ToBytes();
        using var dev = new HidppDevice(io, 255);
        var led = new PerKeyLights(dev, 12);
        await led.Write(new KeyPaint("#FF0000", new()).Frame(0), () => { });
        Assert.Equal(9, io.Written.Count);
        Assert.All(io.Written.Take(8), x => Assert.Equal(new byte[] { 18, 255, 12, 0x3D }, x[..4]));
        Assert.Equal(new byte[] { 17, 255, 12, 0x5D }, io.Written.Last()[..4]);
    }
}
