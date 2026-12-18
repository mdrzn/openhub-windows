using HidSharp;
using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

public sealed record HidppInterface(HidDevice Device, int ProductId, string Product, uint UsagePage, int OutputLength);

/// <summary>Finds Logitech vendor-defined HID collections that accept HID++ long reports.</summary>
public static class HidppEnumerator
{
    public const int LogitechVendorId = 0x046D;

    public static IReadOnlyList<HidppInterface> Find()
    {
        var found = new List<HidppInterface>();
        foreach (var device in DeviceList.Local.GetHidDevices(LogitechVendorId))
        {
            try
            {
                var descriptor = device.GetReportDescriptor();
                uint page = descriptor.DeviceItems.SelectMany(i => i.Usages.GetAllValues()).Select(u => u >> 16).FirstOrDefault();
                bool hasLong = descriptor.OutputReports.Any(r => r.ReportID == HidppReport.LongId);
                if (page is not (0xFF00 or 0xFF43) || !hasLong) continue;
                found.Add(new HidppInterface(device, device.ProductID, SafeName(device), page, device.GetMaxOutputReportLength()));
            }
            catch (Exception) { /* collections we can't read (exclusive, removed) are skipped */ }
        }
        return found;
    }

    static string SafeName(HidDevice device)
    {
        try { return device.GetProductName(); }
        catch (Exception) { return $"PID {device.ProductID:X4}"; }
    }
}
