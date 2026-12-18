using System.Runtime.InteropServices;
using OpenHub.Core.Features;

namespace OpenHub.App;

sealed class SceneSource(SceneMode mode) : ISceneSample
{
    // Only the instantaneous peak of the default render endpoint is read.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator { void A(); void GetDefaultAudioEndpoint(int flow, int role, out Device result); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device { void Activate(ref Guid iid, uint cls, nint args, [MarshalAs(UnmanagedType.Interface)] out Meter meter); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter { void GetPeakValue(out float peak); }
    Meter? meter;
    long next;

    static Meter Connect()
    {
        var enumerator = (Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new("bcde0395-e52f-467c-8e3d-c4579291692e"))!)!;
        try
        {
            enumerator.GetDefaultAudioEndpoint(0, 1, out var endpoint);
            try
            {
                var id = typeof(Meter).GUID;
                endpoint.Activate(ref id, 23, 0, out var result);
                return result;
            }
            finally { Marshal.ReleaseComObject(endpoint); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    [DllImport("user32.dll")] static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc, int x, int y);

    static Rgb Sample()
    {
        int width = GetSystemMetrics(0), height = GetSystemMetrics(1);
        var dc = GetDC(0);
        if (dc == 0) return default;
        try
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int y = 1; y < 6; y += 2) for (int x = 1; x < 10; x += 2)
            {
                uint c = GetPixel(dc, width * x / 10, height * y / 6);
                if (c == uint.MaxValue) continue;
                r += (byte)c; g += (byte)(c >> 8); b += (byte)(c >> 16); n++;
            }
            return n == 0 ? default : new((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }
        finally { ReleaseDC(0, dc); }
    }

    public (double Peak, Rgb Screen) Read()
    {
        if (mode == SceneMode.Screen) return (0, Sample());
        if (mode != SceneMode.Playback) return default;
        if (meter == null || Environment.TickCount64 >= next)
        {
            Dispose();
            meter = Connect();
            next = Environment.TickCount64 + 5000;
        }
        meter.GetPeakValue(out float peak);
        return (peak, default);
    }
    public void Dispose() { if (meter != null) Marshal.ReleaseComObject(meter); meter = null; }
}
