using OpenHub.Core;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Features;

namespace OpenHub.Hid;

public sealed partial class Controller
{
    public async Task<byte> SetBass(byte level, CancellationToken token)
    {
        void Check()
        {
            token.ThrowIfCancellationRequested();
            if (ghub.IsRunning) throw new InvalidOperationException("G HUB active");
        }
        await gate.WaitAsync(token);
        try
        {
            Check();
            var speaker = HidppEnumerator.Find().Single(d => d.ProductId == DeviceCatalog.G560);
            using var io = new HidSharpTransport(speaker.Device);
            using var device = new HidppDevice(io, 0xff);
            return await G560Bass.Apply(device, level, Check);
        }
        finally { gate.Release(); }
    }

    public async Task<string[]> Firmware()
    {
        await gate.WaitAsync();
        try
        {
            List<string> lines = [];
            var devices = HidppEnumerator.Find();
            foreach (var (pid, model) in Models)
            {
                try
                {
                    var item = devices.Single(d => d.ProductId == pid);
                    using var io = new HidSharpTransport(item.Device);
                    using var dev = new HidppDevice(io, 0xff);
                    var f = await Discovery.GetFeatureAsync(dev, FeatureIds.DeviceFwVersion);
                    var r = await dev.CallAsync(f.Index, 1, 0);
                    if (r[0] != 0 || r[1] != 'U' || r[2] is < 48 or > 57) throw new InvalidDataException();
                    lines.Add($"{model}    {(char)r[2]}{r[4]:X2}.{r[5]:X}.{(r[6]<<8 | r[7]):X}");
                }
                catch (Exception) { lines.Add($"{model}    unavailable"); }
            }
            return lines.ToArray();
        }
        finally { gate.Release(); }
    }
}
