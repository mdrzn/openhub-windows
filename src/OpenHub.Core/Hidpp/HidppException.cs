namespace OpenHub.Core.Hidpp;

public sealed class HidppException(byte errorCode, bool isHidpp10)
    : Exception($"HID++ {(isHidpp10 ? "1.0" : "2.0")} error 0x{errorCode:X2} ({NameOf(errorCode, isHidpp10)})")
{
    public byte ErrorCode { get; } = errorCode;
    public bool IsHidpp10 { get; } = isHidpp10;

    static readonly string[] Hidpp20 =
        ["NoError", "Unknown", "InvalidArgument", "OutOfRange", "HardwareError", "LogitechInternal", "InvalidFeatureIndex", "InvalidFunctionId", "Busy", "Unsupported"];
    static readonly string[] Hidpp10 =
        ["Success", "InvalidSubId", "InvalidAddress", "InvalidValue", "ConnectFail", "TooManyDevices", "AlreadyExists", "Busy", "UnknownDevice", "ResourceError", "RequestUnavailable", "InvalidParamValue", "WrongPinCode"];

    static string NameOf(byte code, bool hidpp10)
    {
        var names = hidpp10 ? Hidpp10 : Hidpp20;
        return code < names.Length ? names[code] : "Unknown";
    }
}
