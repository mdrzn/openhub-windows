using System.Text;
using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Tests.Fakes;

/// <summary>Simulates a wired HID++ 2.0 device (IRoot, IFeatureSet, DeviceName) that replies asynchronously.</summary>
public sealed class FakeHidppDevice : IHidppTransport
{
    public byte DeviceIndex { get; init; } = 0xFF;
    public string Name { get; init; } = "G502 HERO";
    /// <summary>Feature table; position i is feature index i + 1 (index 0 is IRoot).</summary>
    public List<(ushort Id, byte Type, byte Version)> Features { get; init; } = [(0x0001, 0, 1), (0x0005, 0, 0)];
    public List<byte[]> Written { get; } = [];
    /// <summary>Return a reply to send instead of the default answer, or null to fall back to it.</summary>
    public Func<HidppMessage, byte[]?>? Override { get; set; }
    public bool Silent { get; set; }
    /// <summary>Scripted answers for (feature index, function): params in, reply values out.</summary>
    public Dictionary<(byte Feature, byte Function), Func<byte[], byte[]>> Handlers { get; } = [];
    /// <summary>Every request that reached a scripted handler, in order.</summary>
    public List<HidppMessage> Handled { get; } = [];

    public event Action<byte[]>? ReportReceived;

    public void Write(byte[] report)
    {
        Written.Add(report);
        if (Silent) return;
        var request = HidppMessage.TryParse(report)!;
        var reply = Override?.Invoke(request) ?? Answer(request);
        Task.Run(() => ReportReceived?.Invoke(reply));
    }

    public void Push(byte[] report) => ReportReceived?.Invoke(report);

    public void Dispose() { }

    public static byte[] Reply(HidppMessage request, params byte[] values)
    {
        var p = new byte[16];
        values.CopyTo(p, 0);
        return (request with { Params = p }).ToBytes();
    }

    public static byte[] Error(HidppMessage request, byte code)
    {
        var p = new byte[16];
        p[0] = request.FunctionSwId;
        p[1] = code;
        return new HidppMessage(HidppReport.LongId, request.DeviceIndex, 0xFF, request.FeatureIndex, p).ToBytes();
    }

    byte[] Answer(HidppMessage r)
    {
        if (r.DeviceIndex != DeviceIndex) return Error(r, 0x01);
        if (r.FeatureIndex == 0 && r.Function == 0)
        {
            ushort id = (ushort)(r.Params[0] << 8 | r.Params[1]);
            int i = Features.FindIndex(f => f.Id == id);
            return i < 0 ? Reply(r, 0) : Reply(r, (byte)(i + 1), Features[i].Type, Features[i].Version);
        }
        if (r.FeatureIndex == 0 && r.Function == 1) return Reply(r, 4, 2, r.Params[2]);
        if (Handlers.TryGetValue((r.FeatureIndex, r.Function), out var handler))
        {
            Handled.Add(r);
            return Reply(r, handler(r.Params));
        }
        if (r.FeatureIndex == 0 || r.FeatureIndex > Features.Count) return Error(r, 0x06);

        var feature = Features[r.FeatureIndex - 1];
        switch (feature.Id, r.Function)
        {
            case (0x0001, 0): return Reply(r, (byte)Features.Count);
            case (0x0001, 1):
                var f = Features[r.Params[0] - 1];
                return Reply(r, (byte)(f.Id >> 8), (byte)f.Id, f.Type, f.Version);
            case (0x0005, 0): return Reply(r, (byte)Name.Length);
            case (0x0005, 1):
                var chars = Encoding.ASCII.GetBytes(Name[r.Params[0]..]);
                return Reply(r, chars.Take(16).ToArray());
            default: return Error(r, 0x07);
        }
    }
}
