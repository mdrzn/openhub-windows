using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

/// <summary>One clock for every device. Wait for writes instead of accumulating late frames.</summary>
sealed class SceneSession : IDisposable
{
    readonly List<(IHidppTransport Link, HidppDevice Device)> handles = [];
    readonly List<(ColorLedEffects Controller, LedZone Zone)> targets = [];
    readonly Dictionary<int, Rgb> last = [];

    int keyboardIndex = -1;
    public Rgb? KeyboardColor { get; private set; }

    public async Task Connect(IHidppTransport link,bool keyboard=false)
    {
        var device = new HidppDevice(link, 0xff);
        handles.Add((link, device));
        var index = await Discovery.GetFeatureIndexAsync(device, FeatureIds.ColorLedEffects);
        if (index == 0) throw new NotSupportedException("Device has no colour effects.");
        var leds = new ColorLedEffects(device, index);
        foreach (var zone in await leds.ReadZonesAsync())
            if (zone.Effects.Any(e => e.EffectId == ColorLedEffects.EffectFixed))
            {
                if (keyboard) keyboardIndex=targets.Count;
                targets.Add((leds,zone));
            }
    }

    public async Task Frame(Scene scene, long time, (double Peak, Rgb Screen) sample, CancellationToken cancel)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            var next = scene.At(time, i, targets.Count, sample.Peak, sample.Screen);
            if (last.TryGetValue(i, out var current) && next == current) continue;
            cancel.ThrowIfCancellationRequested();
            var (controller, zone) = targets[i];
            await controller.SetZoneEffectAsync(zone, new LightEffect.Fixed(next));
            last[i] = next;
            if(i==keyboardIndex) KeyboardColor=next;
        }
    }

    public void Dispose()
    {
        foreach (var (io, dev) in handles) { dev.Dispose(); io.Dispose(); }
    }
}
