using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests.Features;

public class MouseFeaturesTests
{
    [Fact]
    public async Task Dpi_list_reads_values_and_step_ranges()
    {
        var fake = new FakeHidppDevice();
        // 100, step 50, 25600 → a range from 100 to 25600 in steps of 50
        fake.Handlers[(10, 1)] = p => [p[0], 0x00, 0x64, 0xE0, 0x32, 0x64, 0x00, 0x00, 0x00];
        using var d = new HidppDevice(fake, 0xFF);
        var caps = await new AdjustableDpi(d, 10).GetCapabilitiesAsync();
        Assert.Equal((100, 25600, 50), (caps.Min, caps.Max, caps.Step));
        Assert.True(caps.Accepts(1400));
        Assert.False(caps.Accepts(1425));
    }

    [Fact]
    public async Task Dpi_get_and_set_use_big_endian()
    {
        var fake = new FakeHidppDevice();
        fake.Handlers[(10, 2)] = p => [p[0], 0x05, 0x78, 0x09, 0x60];
        fake.Handlers[(10, 3)] = p => p[..3];
        using var d = new HidppDevice(fake, 0xFF);
        var dpi = new AdjustableDpi(d, 10);
        Assert.Equal(1400, await dpi.GetDpiAsync());
        await dpi.SetDpiAsync(2400);
        Assert.Equal(new byte[] { 0, 0x09, 0x60 }, fake.Handled.Last().Params[..3]);
    }

    [Fact]
    public async Task Report_rate_list_decodes_the_bitmask_as_milliseconds()
    {
        var fake = new FakeHidppDevice();
        fake.Handlers[(11, 0)] = _ => [0b1000_1011];
        fake.Handlers[(11, 1)] = _ => [1];
        fake.Handlers[(11, 2)] = p => [];
        using var d = new HidppDevice(fake, 0xFF);
        var rate = new ReportRate(d, 11);
        Assert.Equal(new[] { 1, 2, 4, 8 }, await rate.GetSupportedIntervalsAsync());
        Assert.Equal(1, await rate.GetIntervalAsync());
        await rate.SetIntervalAsync(2);
        Assert.Equal(2, fake.Handled.Last().Params[0]);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => rate.SetIntervalAsync(3));
    }
}
