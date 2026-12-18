using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Features;

/// <summary>Feature 0x8060 (Adjustable Report Rate). Rates are report intervals in ms; bit n of the list = (n+1) ms.</summary>
public sealed class ReportRate(HidppDevice device, byte featureIndex)
{
    public async Task<IReadOnlyList<int>> GetSupportedIntervalsAsync()
    {
        byte mask = (await device.CallAsync(featureIndex, 0))[0];
        return Enumerable.Range(0, 8).Where(bit => (mask & (1 << bit)) != 0).Select(bit => bit + 1).ToList();
    }

    public async Task<int> GetIntervalAsync() => (await device.CallAsync(featureIndex, 1))[0];

    public async Task SetIntervalAsync(int ms)
    {
        if (!(await GetSupportedIntervalsAsync()).Contains(ms))
            throw new ArgumentOutOfRangeException(nameof(ms), ms, "Report interval not supported by the device");
        await device.CallAsync(featureIndex, 2, (byte)ms);
    }
}
