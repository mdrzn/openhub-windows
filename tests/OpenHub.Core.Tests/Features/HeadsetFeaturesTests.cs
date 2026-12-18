using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests.Features;

public class HeadsetFeaturesTests
{
    [Fact]
    public async Task Sidetone_is_clamped_to_0_100()
    {
        var fake = new FakeHidppDevice();
        fake.Handlers[(7, 0)] = _ => [35];
        fake.Handlers[(7, 1)] = p => [p[0]];
        using var d = new HidppDevice(fake, 0xFF);
        var sidetone = new Sidetone(d, 7);
        Assert.Equal(35, await sidetone.GetAsync());
        await sidetone.SetAsync(150);
        Assert.Equal(100, fake.Handled.Last().Params[0]);
    }

    [Theory]
    [InlineData(4100, 0x01, 100, false)]
    [InlineData(3800, 0x01, 50, false)]   // halfway between 3850 (60%) and 3750 (40%)
    [InlineData(3150, 0x03, 0, true)]
    public async Task Battery_converts_voltage_to_percent(int mv, byte state, int percent, bool charging)
    {
        var fake = new FakeHidppDevice();
        fake.Handlers[(8, 0)] = _ => [(byte)(mv >> 8), (byte)mv, state];
        using var d = new HidppDevice(fake, 0xFF);
        var b = await new AdcBattery(d, 8).ReadAsync();
        Assert.Equal((mv, percent, charging), (b!.Millivolts, b.Percent, b.Charging));
    }

    [Fact]
    public async Task Battery_below_calibration_means_headset_off()
    {
        var fake = new FakeHidppDevice();
        fake.Handlers[(8, 0)] = _ => [0, 0, 0];
        using var d = new HidppDevice(fake, 0xFF);
        Assert.Null(await new AdcBattery(d, 8).ReadAsync());
    }
}
