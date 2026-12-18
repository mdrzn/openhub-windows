using OpenHub.Core;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Features;

namespace OpenHub.Hid;

public record HeadsetState(int Minutes, int Sidetone);

public static class HeadsetControls
{
    public static async Task<HeadsetState> Open(HeadsetState? change = null)
    {
        var links = HidppEnumerator.Find().Where(k => k.ProductId == DeviceCatalog.G733).ToArray();
        if (links.Length != 1) throw new InvalidOperationException("One G733 receiver is required.");
        using var io = new HidSharpTransport(links[0].Device);
        using var device = new HidppDevice(io, 0xff);
        var feature = await Discovery.GetFeatureAsync(device, FeatureIds.AdcMeasurement);
        if (await new AdcBattery(device, feature.Index).ReadAsync() == null) throw new InvalidOperationException("Headset is off.");
        var idle = new IdleTimer(device, feature);
        var monitor = new Sidetone(device, (await Discovery.GetFeatureAsync(device, FeatureIds.Sidetone)).Index);
        async Task<HeadsetState> Read() => new(await idle.Read(), await monitor.GetAsync());
        var current = await Read();
        if (change == null) return current;
        if (change.Minutes is < 0 or > 255 || change.Sidetone is < 0 or > 100) throw new InvalidDataException("Unsupported headset value");
        void Check()
        {
            if (GHubDetector.ForThisMachine().IsRunning) throw new InvalidOperationException("Quit G HUB before applying changes.");
        }
        if (change.Minutes != current.Minutes) { Check(); await idle.Set(change.Minutes); }
        if (change.Sidetone != current.Sidetone) { Check(); await monitor.SetAsync(change.Sidetone); }
        var after = await Read();
        if (after != change) throw new IOException("Headset verification failed. Reopen to check current values.");
        return after;
    }
}
