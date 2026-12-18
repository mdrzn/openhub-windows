using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Features;

public static class G560Bass
{
    public static byte Target(TimeOnly local) => local.Hour is >= 9 and < 23 ? (byte)70 : (byte)35;

    public static async Task<byte> Apply(HidppDevice device, byte target, Action check)
    {
        if (target > 100) throw new ArgumentOutOfRangeException(nameof(target));
        var index = (await Discovery.GetFeatureAsync(device, 0x8305)).Index;
        async Task<byte> Read() => (await device.CallAsync(index, 0))[0];
        var old = await Read();
        if (old > 100) throw new InvalidDataException("Unexpected G560 bass level");
        if (old == target) return old;
        check();
        await device.CallAsync(index, 1, target);
        await Task.Delay(350);
        if (await Read() != target) throw new IOException("G560 bass readback mismatch");
        return target;
    }
}
