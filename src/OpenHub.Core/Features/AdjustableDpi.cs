using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Features;

public sealed record DpiCapabilities(int Min, int Max, int Step, IReadOnlyList<int> Values)
{
    public bool Accepts(int dpi) => Step > 0 ? dpi >= Min && dpi <= Max && (dpi - Min) % Step == 0 : Values.Contains(dpi);
}

/// <summary>Feature 0x2201 (Adjustable DPI), sensor 0. The DPI list mixes values and 0xE000|step markers (libratbag).</summary>
public sealed class AdjustableDpi(HidppDevice device, byte featureIndex, byte sensor = 0)
{
    public async Task<DpiCapabilities> GetCapabilitiesAsync()
    {
        var r = await device.CallAsync(featureIndex, 1, sensor);
        var values = new List<int>();
        int step = 0;
        for (int i = 1; i + 1 < r.Length; i += 2)
        {
            int v = r[i] << 8 | r[i + 1];
            if (v == 0) break;
            if (v > 0xE000) step = v - 0xE000;
            else values.Add(v);
        }
        return new DpiCapabilities(values.Min(), values.Max(), step, values);
    }

    public async Task<int> GetDpiAsync()
    {
        var r = await device.CallAsync(featureIndex, 2, sensor);
        return r[1] << 8 | r[2];
    }

    public Task SetDpiAsync(int dpi) => device.CallAsync(featureIndex, 3, sensor, (byte)(dpi >> 8), (byte)dpi);
}
