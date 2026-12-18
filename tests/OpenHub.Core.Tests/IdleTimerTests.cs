using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;
namespace OpenHub.Core.Tests;

public class IdleTimerTests
{
    [Fact]
    public async Task CheckVersionThroughRootAndVerify()
    {
        var io = new FakeHidppDevice { Features = [(1, 0, 1), (0x1f20, 0, 4)] };
        io.Override = request => request.FeatureIndex == 1 && request.Function == 1 && request.Params[0] == 2
            ? FakeHidppDevice.Reply(request, 0x1f, 0x20, 0, 0) : null;
        byte minutes = 30;
        io.Handlers[(2, 1)] = _ => [minutes];
        io.Handlers[(2, 2)] = args => { minutes = args[0]; return []; };
        using var dev = new HidppDevice(io, 0xff);
        var map = await Discovery.ReadFeatureMapAsync(dev);
        var adc = map.All.Single(f => f.Id == FeatureIds.AdcMeasurement);
        Assert.Equal(4, adc.Version);
        var timer = new IdleTimer(dev, adc);
        Assert.Equal(30, await timer.Read());
        await timer.Set(0);
        Assert.Equal(0, minutes);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => timer.Set(256));
        Assert.Throws<NotSupportedException>(() => new IdleTimer(dev, adc with { Version = 1 }));
    }
}
