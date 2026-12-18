using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests.Hidpp;

public class DiscoveryTests
{
    [Fact]
    public async Task Reads_protocol_version()
    {
        using var d = new HidppDevice(new FakeHidppDevice(), 0xFF);
        Assert.Equal(new ProtocolVersion(4, 2), await Discovery.GetProtocolVersionAsync(d));
    }

    [Fact]
    public async Task Reads_full_feature_table_including_root()
    {
        var fake = new FakeHidppDevice { Features = [(0x0001, 0, 1), (0x0005, 0, 0), (0x2201, 0, 2), (0x00D0, 0x40, 3)] };
        using var d = new HidppDevice(fake, 0xFF);
        var map = await Discovery.ReadFeatureMapAsync(d);
        Assert.Equal(5, map.All.Count);
        Assert.Equal(3, map.IndexOf(FeatureIds.AdjustableDpi));
        Assert.Contains(map.All, f => f.Id == 0x00D0 && f.IsHidden); // listed for the probe, still not resolvable
    }

    [Fact]
    public async Task Device_without_feature_set_has_only_root()
    {
        using var d = new HidppDevice(new FakeHidppDevice { Features = [] }, 0xFF);
        Assert.Single((await Discovery.ReadFeatureMapAsync(d)).All);
    }

    [Fact]
    public async Task Reads_names_longer_than_one_report()
    {
        var fake = new FakeHidppDevice { Name = "G733 Gaming Headset Lightspeed" };
        using var d = new HidppDevice(fake, 0xFF);
        var map = await Discovery.ReadFeatureMapAsync(d);
        Assert.Equal("G733 Gaming Headset Lightspeed", await Discovery.ReadNameAsync(d, map));
    }
}
