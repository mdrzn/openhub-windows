using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Features;

/// <summary>Feature 0x8300 (Sidetone), level 0–100 (HeadsetControl: fn0 get, fn1 set).</summary>
public sealed class Sidetone(HidppDevice device, byte featureIndex)
{
    public async Task<int> GetAsync() => (await device.CallAsync(featureIndex, 0))[0];

    public Task SetAsync(int level) => device.CallAsync(featureIndex, 1, (byte)Math.Clamp(level, 0, 100));
}

public sealed record BatteryReading(int Millivolts, int Percent, bool Charging);

/// <summary>Feature 0x1F20 (ADC measurement): battery voltage plus charge state, converted with HeadsetControl's G633/G733 curve.</summary>
public sealed class AdcBattery(HidppDevice device, byte featureIndex)
{
    static readonly (int Mv, int Percent)[] Curve =
        [(4100, 100), (3950, 80), (3850, 60), (3750, 40), (3650, 20), (3500, 10), (3300, 5), (3150, 0)];

    /// <summary>Null when the reading is below the curve: the headset is off or out of range.</summary>
    public async Task<BatteryReading?> ReadAsync()
    {
        var r = await device.CallAsync(featureIndex, 0);
        int mv = r[0] << 8 | r[1];
        if (mv < Curve[^1].Mv) return null;
        return new BatteryReading(mv, ToPercent(mv), Charging: (r[2] & 2) != 0);
    }

    static int ToPercent(int mv)
    {
        if (mv >= Curve[0].Mv) return 100;
        for (int i = 1; i < Curve.Length; i++)
        {
            var (hiMv, hiPct) = Curve[i - 1];
            var (loMv, loPct) = Curve[i];
            if (mv >= loMv) return loPct + (int)Math.Round((double)(mv - loMv) * (hiPct - loPct) / (hiMv - loMv));
        }
        return 0;
    }
}

/// <summary>0x1F20 version 2 and later. The timer is device-wide, so it is only set manually.</summary>
public sealed class IdleTimer
{
    readonly HidppDevice dev;
    readonly byte index;
    public IdleTimer(HidppDevice device, FeatureInfo adc)
    {
        if (adc.Id != FeatureIds.AdcMeasurement || adc.Version < 2 || adc.Index == 0)
            throw new NotSupportedException("Auto power-off needs ADC v2 or newer");
        dev = device; index = adc.Index;
    }
    public async Task<int> Read() => (await dev.CallAsync(index, 1))[0];
    public async Task Set(int minutes)
    {
        if (minutes is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(minutes));
        await dev.CallAsync(index, 2, (byte)minutes);
        if ((await Read()) != minutes) throw new IOException("Auto-off readback mismatch");
    }
}
