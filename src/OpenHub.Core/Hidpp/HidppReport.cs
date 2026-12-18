namespace OpenHub.Core.Hidpp;

/// <summary>HID++ report ids and their fixed lengths.</summary>
public static class HidppReport
{
    public const byte ShortId = 0x10, LongId = 0x11, VeryLongId = 0x12;
    public const int ShortLength = 7, LongLength = 20, VeryLongLength = 64;

    public static int LengthOf(byte reportId) => reportId switch
    {
        ShortId => ShortLength,
        LongId => LongLength,
        VeryLongId => VeryLongLength,
        _ => 0,
    };
}
