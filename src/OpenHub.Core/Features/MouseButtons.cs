using OpenHub.Core.Hidpp;
using System.Buffers.Binary;

namespace OpenHub.Core.Features;

public readonly record struct ButtonChange(int Number, bool Down);

/// <summary>G502 HERO 0x8110. Software ID 0 notifications report the entire pressed set.
/// The bit positions are protocol numbers, not printed G-key labels.
/// See https://github.com/libratbag/libratbag/issues/1831.
/// </summary>
public sealed class MouseButtons(byte deviceIndex, byte featureIndex)
{
    // G502 HERO C08B. Keep stored triggers stable across UI label changes.
    public static string Label(string trigger) => trigger switch
    {
        "G502 bit 3" => "G4 · Back",
        "G502 bit 4" => "G5 · Forward",
        "G502 bit 5" => "G6 · Sniper",
        "G502 bit 7" => "G8 · Front",
        "G502 bit 6" => "G7 · Rear",
        "G502 bit 8" => "G9 · Centre",
        "G502 bit 10" => "Tilt left",
        "G502 bit 9" => "Tilt right",
        _ => trigger
    };

    ushort previous;
    public IEnumerable<ButtonChange> Decode(HidppMessage report)
    {
        if (featureIndex == 0 || report.DeviceIndex != deviceIndex || report.FeatureIndex != featureIndex ||
            report.FunctionSwId != 0 || report.ReportId != HidppReport.LongId || report.Params.Length < 2)
            return [];
        ushort state = BinaryPrimitives.ReadUInt16BigEndian(report.Params);
        if (state > 0x7ff) return [];
        return Transition(state);
    }

    public IEnumerable<ButtonChange> Reset() => Transition(0);
    List<ButtonChange> Transition(ushort current)
    {
        List<ButtonChange> changes = [];
        for (int i = 0; i < 11; i++)
        {
            int mask = 1 << i;
            if (((current ^ previous) & mask) != 0) changes.Add(new(i + 1, (current & mask) != 0));
        }
        previous = current;
        return changes;
    }
}
