namespace OpenHub.Core.Hidpp;

/// <summary>One HID++ report: [reportId, deviceIndex, featureIndex, function&lt;&lt;4 | swId, params...].</summary>
public sealed record HidppMessage(byte ReportId, byte DeviceIndex, byte FeatureIndex, byte FunctionSwId, byte[] Params)
{
    public byte Function => (byte)(FunctionSwId >> 4);
    public byte SwId => (byte)(FunctionSwId & 0x0F);

    public static HidppMessage Request(byte deviceIndex, byte featureIndex, byte function, byte swId, ReadOnlySpan<byte> args)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(function, (byte)0x0F);
        if (swId is 0 or > 0x0F) throw new ArgumentOutOfRangeException(nameof(swId), "swId must be 1..15; 0 marks notifications");
        if (args.Length > HidppReport.LongLength - 4) throw new ArgumentException("Too many parameters for a long report", nameof(args));
        var p = new byte[HidppReport.LongLength - 4];
        args.CopyTo(p);
        return new HidppMessage(HidppReport.LongId, deviceIndex, featureIndex, (byte)(function << 4 | swId), p);
    }

    public byte[] ToBytes()
    {
        var bytes = new byte[HidppReport.LengthOf(ReportId)];
        bytes[0] = ReportId;
        bytes[1] = DeviceIndex;
        bytes[2] = FeatureIndex;
        bytes[3] = FunctionSwId;
        Params.AsSpan(0, Math.Min(Params.Length, bytes.Length - 4)).CopyTo(bytes.AsSpan(4));
        return bytes;
    }

    /// <summary>Parses a raw input report; returns null for non-HID++ or truncated data. Extra trailing bytes are ignored.</summary>
    public static HidppMessage? TryParse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4) return null;
        int length = HidppReport.LengthOf(data[0]);
        if (length == 0 || data.Length < length) return null;
        return new HidppMessage(data[0], data[1], data[2], data[3], data[4..length].ToArray());
    }
}
