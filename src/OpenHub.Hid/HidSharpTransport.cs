using HidSharp;
using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

/// <summary>IHidppTransport over one HidSharp stream, with a background read thread.</summary>
public sealed class HidSharpTransport : IHidppTransport
{
    readonly HidStream _stream;
    readonly int _outputLength;
    volatile bool _stopped;

    public HidSharpTransport(HidDevice device)
    {
        _outputLength = device.GetMaxOutputReportLength();
        if (!device.TryOpen(out _stream)) throw new IOException($"Cannot open HID device {device.DevicePath}");
        _stream.ReadTimeout = 500;
        new Thread(ReadLoop) { IsBackground = true, Name = $"hidpp-read-{device.ProductID:X4}" }.Start();
    }

    public event Action<byte[]>? ReportReceived;

    public void Write(byte[] report)
    {
        if (report.Length > _outputLength) throw new IOException("HID report exceeds endpoint size");
        var buffer = new byte[_outputLength];
        Array.Copy(report, buffer, Math.Min(report.Length, buffer.Length));
        _stream.Write(buffer);
    }

    void ReadLoop()
    {
        var buffer = new byte[_stream.Device.GetMaxInputReportLength()];
        while (!_stopped)
        {
            int read;
            try { read = _stream.Read(buffer, 0, buffer.Length); }
            catch (TimeoutException) { continue; }
            catch (Exception) { break; } // device unplugged or stream disposed
            if (read > 0) ReportReceived?.Invoke(buffer[..read]);
        }
    }

    public void Dispose()
    {
        _stopped = true;
        _stream.Dispose();
    }
}
