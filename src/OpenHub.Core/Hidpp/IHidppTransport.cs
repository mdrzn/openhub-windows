namespace OpenHub.Core.Hidpp;

/// <summary>One open HID++ collection. Write sends a full report; every input report is raised on ReportReceived.</summary>
public interface IHidppTransport : IDisposable
{
    void Write(byte[] report);
    event Action<byte[]>? ReportReceived;
}
