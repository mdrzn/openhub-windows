namespace OpenHub.Core.Hidpp;

/// <summary>
/// HID++ 2.0 request/response on one device index of a transport. Calls are serialised; a response is matched by
/// device index, feature index and the function|swId byte, so traffic from other hosts (another swId) is ignored.
/// </summary>
public sealed class HidppDevice : IDisposable
{
    readonly IHidppTransport _transport;
    readonly byte _swId;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly Lock _lock = new();
    (HidppMessage Request, TaskCompletionSource<HidppMessage> Done)? _pending;

    public HidppDevice(IHidppTransport transport, byte deviceIndex, byte swId = 0x0D, TimeSpan? timeout = null)
    {
        _transport = transport;
        _swId = swId;
        DeviceIndex = deviceIndex;
        Timeout = timeout ?? TimeSpan.FromSeconds(1);
        _transport.ReportReceived += OnReport;
    }

    public byte DeviceIndex { get; }
    public TimeSpan Timeout { get; }

    /// <summary>Unsolicited reports (swId 0) from this device: button events, battery changes and the like.</summary>
    public event Action<HidppMessage>? Notification;

    public Task<byte[]> CallAsync(byte featureIndex, byte function, params byte[] args)
        => ExchangeAsync(HidppMessage.Request(DeviceIndex, featureIndex, function, _swId, args));

    internal Task<byte[]> SendKeyboardFrameAsync(byte featureIndex, byte[] payload)
    {
        if (featureIndex == 0 || payload.Length != 60) throw new ArgumentException("Expected a complete key frame");
        return ExchangeAsync(new HidppMessage(HidppReport.VeryLongId, DeviceIndex, featureIndex, (byte)(0x30 | _swId), payload));
    }

    async Task<byte[]> ExchangeAsync(HidppMessage request)
    {
        await _gate.WaitAsync();
        try
        {
            var done = new TaskCompletionSource<HidppMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_lock) _pending = (request, done);
            _transport.Write(request.ToBytes());
            if (await Task.WhenAny(done.Task, Task.Delay(Timeout)) != done.Task)
                throw new TimeoutException($"No HID++ response from device 0x{DeviceIndex:X2} (feature index {request.FeatureIndex}, function {request.Function})");
            return (await done.Task).Params;
        }
        finally
        {
            lock (_lock) _pending = null;
            _gate.Release();
        }
    }

    void OnReport(byte[] data)
    {
        var msg = HidppMessage.TryParse(data);
        if (msg is null || msg.DeviceIndex != DeviceIndex) return;
        lock (_lock)
        {
            if (_pending is var (request, done))
            {
                if (msg.FeatureIndex == request.FeatureIndex && msg.FunctionSwId == request.FunctionSwId)
                {
                    done.TrySetResult(msg);
                    return;
                }
                // Errors: [0xFF (2.0) or 0x8F (1.0), original feature index, original function|swId, code]
                bool isError = msg.FeatureIndex is 0xFF or 0x8F;
                if (isError && msg.FunctionSwId == request.FeatureIndex && msg.Params[0] == request.FunctionSwId)
                {
                    done.TrySetException(new HidppException(msg.Params[1], isHidpp10: msg.FeatureIndex == 0x8F));
                    return;
                }
            }
        }
        if (msg.SwId == 0) Notification?.Invoke(msg);
    }

    public void Dispose()
    {
        _transport.ReportReceived -= OnReport;
        _gate.Dispose();
    }
}
