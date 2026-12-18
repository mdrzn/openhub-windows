using OpenHub.Core;
using HidSharp;
using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

/// <summary>G512 RGB writes use FF43:0604. The acknowledgement arrives on FF43:0602.</summary>
public sealed class KeyboardLink : IHidppTransport
{
    readonly HidSharpTransport shortLink, longLink;

    public KeyboardLink(HidppInterface keyboard)
    {
        if (keyboard.ProductId != DeviceCatalog.G512) throw new NotSupportedException("Expected G512");
        var channels = DeviceList.Local.GetHidDevices(HidppEnumerator.LogitechVendorId, DeviceCatalog.G512)
            .Where(d => d.GetMaxOutputReportLength() == 64 && d.GetReportDescriptor().OutputReports.Any(r => r.ReportID == HidppReport.VeryLongId))
            .ToArray();
        if (channels.Length != 1) throw new IOException("Connect one G512 with the RGB interface available");
        shortLink = new HidSharpTransport(keyboard.Device);
        try { longLink = new HidSharpTransport(channels[0]); }
        catch { shortLink.Dispose(); throw; }
        shortLink.ReportReceived += Forward;
        longLink.ReportReceived += Forward;
    }

    void Forward(byte[] report) => ReportReceived?.Invoke(report);
    public event Action<byte[]>? ReportReceived;
    public void Write(byte[] data) => (data[0] == HidppReport.VeryLongId ? longLink : shortLink).Write(data);
    public void Dispose()
    {
        shortLink.ReportReceived -= Forward;
        longLink.ReportReceived -= Forward;
        longLink.Dispose();
        shortLink.Dispose();
    }
}
