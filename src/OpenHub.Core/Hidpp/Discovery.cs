using System.Text;

namespace OpenHub.Core.Hidpp;

public sealed record ProtocolVersion(byte Major, byte Minor);

/// <summary>Read-only queries every HID++ 2.0 device answers: IRoot, IFeatureSet and DeviceName.</summary>
public static class Discovery
{
    const byte RootIndex = 0x00;

    public static async Task<ProtocolVersion> GetProtocolVersionAsync(HidppDevice device)
    {
        var r = await device.CallAsync(RootIndex, 0x01, 0x00, 0x00, 0x5A);
        return new ProtocolVersion(r[0], r[1]);
    }

    /// <summary>Feature index of <paramref name="featureId"/>, or 0 when the device lacks it.</summary>
    public static async Task<byte> GetFeatureIndexAsync(HidppDevice device, ushort featureId)
        => (await device.CallAsync(RootIndex, 0x00, (byte)(featureId >> 8), (byte)featureId))[0];

    /// Some receivers omit version bytes in IFeatureSet but report them through IRoot.
    public static async Task<FeatureInfo> GetFeatureAsync(HidppDevice device, ushort featureId)
    {
        if (FeatureIds.IsDenied(featureId)) throw new InvalidOperationException("Blocked device feature");
        var response = await device.CallAsync(RootIndex, 0, (byte)(featureId >> 8), (byte)featureId);
        if (response[0] == 0) throw new NotSupportedException($"Feature {featureId:X4} not available");
        return new FeatureInfo(response[0], featureId, response[1], response[2]);
    }

    public static async Task<FeatureMap> ReadFeatureMapAsync(HidppDevice device, CancellationToken token = default)
    {
        var features = new List<FeatureInfo> { new(RootIndex, FeatureIds.Root, 0, 0) };
        byte setIndex = await GetFeatureIndexAsync(device, FeatureIds.FeatureSet);
        if (setIndex == 0) return new FeatureMap(features);

        int count = (await device.CallAsync(setIndex, 0x00))[0];
        for (int i = 1; i <= count; i++)
        {
            token.ThrowIfCancellationRequested();
            var r = await device.CallAsync(setIndex, 0x01, (byte)i);
            ushort id = (ushort)(r[0] << 8 | r[1]);
            var feature = new FeatureInfo((byte)i, id, r[2], r[3]);
            if (id == FeatureIds.AdcMeasurement && feature.Version == 0)
            {
                var direct = await GetFeatureAsync(device, id);
                if (direct.Index == i) feature = feature with { Version = direct.Version };
            }
            features.Add(feature);
        }
        return new FeatureMap(features);
    }

    public static async Task<string?> ReadNameAsync(HidppDevice device, FeatureMap map)
    {
        if (!map.Has(FeatureIds.DeviceName)) return null;
        byte index = map.IndexOf(FeatureIds.DeviceName);
        int length = (await device.CallAsync(index, 0x00))[0];
        var name = new StringBuilder();
        while (name.Length < length)
        {
            var r = await device.CallAsync(index, 0x01, (byte)name.Length);
            var chunk = Encoding.ASCII.GetString(r, 0, Math.Min(length - name.Length, r.Length)).TrimEnd('\0');
            if (chunk.Length == 0) break;
            name.Append(chunk);
        }
        return name.ToString();
    }
}
