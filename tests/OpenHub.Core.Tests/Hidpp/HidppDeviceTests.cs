using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests.Hidpp;

public class HidppDeviceTests
{
    [Fact]
    public async Task Call_returns_the_matching_response_params()
    {
        var fake = new FakeHidppDevice();
        using var device = new HidppDevice(fake, 0xFF);
        var result = await device.CallAsync(0x00, 0x01, 0, 0, 0x5A);
        Assert.Equal(new byte[] { 4, 2, 0x5A }, result[..3]);
        Assert.Equal(new byte[] { 0x11, 0xFF, 0x00, 0x1D }, fake.Written[0][..4]);
    }

    [Fact]
    public async Task Responses_for_another_host_swid_are_ignored()
    {
        // G HUB (or anything else) talking to the same device must not complete our request.
        var fake = new FakeHidppDevice
        {
            Override = r => FakeHidppDevice.Reply(r with { FunctionSwId = (byte)(r.Function << 4 | 0x3) }, 9),
        };
        using var device = new HidppDevice(fake, 0xFF, timeout: TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAsync<TimeoutException>(() => device.CallAsync(0x00, 0x01));
    }

    [Fact]
    public async Task Hidpp20_error_becomes_exception_with_code()
    {
        var fake = new FakeHidppDevice();
        using var device = new HidppDevice(fake, 0xFF);
        var e = await Assert.ThrowsAsync<HidppException>(() => device.CallAsync(0x09, 0x00));
        Assert.Equal(0x06, e.ErrorCode);
        Assert.False(e.IsHidpp10);
        Assert.Contains("InvalidFeatureIndex", e.Message);
    }

    [Fact]
    public async Task Hidpp10_receiver_error_becomes_exception()
    {
        var fake = new FakeHidppDevice
        {
            Override = r => new HidppMessage(HidppReport.ShortId, r.DeviceIndex, 0x8F, r.FeatureIndex, [r.FunctionSwId, 0x01, 0]).ToBytes(),
        };
        using var device = new HidppDevice(fake, 0xFF);
        var e = await Assert.ThrowsAsync<HidppException>(() => device.CallAsync(0x00, 0x01));
        Assert.True(e.IsHidpp10);
        Assert.Equal(0x01, e.ErrorCode);
    }

    [Fact]
    public async Task Silent_device_times_out()
    {
        using var device = new HidppDevice(new FakeHidppDevice { Silent = true }, 0xFF, timeout: TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAsync<TimeoutException>(() => device.CallAsync(0x00, 0x01));
    }

    [Fact]
    public void Notifications_with_swid_zero_are_raised_for_this_device_only()
    {
        var fake = new FakeHidppDevice();
        using var device = new HidppDevice(fake, 0xFF);
        var seen = new List<HidppMessage>();
        device.Notification += seen.Add;
        fake.Push(new HidppMessage(HidppReport.LongId, 0xFF, 0x04, 0x00, new byte[16]).ToBytes());
        fake.Push(new HidppMessage(HidppReport.LongId, 0x01, 0x04, 0x00, new byte[16]).ToBytes());
        Assert.Single(seen);
        Assert.Equal(0x04, seen[0].FeatureIndex);
    }

    [Fact]
    public void Dispose_unsubscribes_from_transport()
    {
        var fake = new FakeHidppDevice();
        var device = new HidppDevice(fake, 0xFF);
        int count = 0;
        device.Notification += _ => count++;
        device.Dispose();
        fake.Push(new HidppMessage(HidppReport.LongId, 0xFF, 0x04, 0x00, new byte[16]).ToBytes());
        Assert.Equal(0, count);
    }
}
