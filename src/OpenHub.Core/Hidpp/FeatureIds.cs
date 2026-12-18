namespace OpenHub.Core.Hidpp;

/// <summary>HID++ 2.0 feature ids (as listed by Solaar/libratbag) and the deny-list of firmware-level features.</summary>
public static class FeatureIds
{
    public const ushort Root = 0x0000, FeatureSet = 0x0001, DeviceFwVersion = 0x0003, DeviceName = 0x0005;
    public const ushort AdjustableDpi = 0x2201, ReportRate = 0x8060, ColorLedEffects = 0x8070, RgbEffects = 0x8071;
    public const ushort PerKeyLighting = 0x8080, PerKeyLightingV2 = 0x8081, OnboardProfiles = 0x8100, ReprogControlsV4 = 0x1B04;
    public const ushort DisableKeysByUsage = 0x4522, UnifiedBattery = 0x1004, AdcMeasurement = 0x1F20, Sidetone = 0x8300;

    static readonly Dictionary<ushort, string> Names = new()
    {
        [0x0000] = "Root", [0x0001] = "FeatureSet", [0x0002] = "FeatureInfo", [0x0003] = "DeviceFwVersion",
        [0x0004] = "DeviceUnitId", [0x0005] = "DeviceName", [0x0006] = "DeviceGroups", [0x0007] = "DeviceFriendlyName",
        [0x0008] = "KeepAlive", [0x0020] = "ConfigChange", [0x0021] = "CryptoId", [0x0030] = "TargetSoftware",
        [0x0040] = "WirelessSignalStrength", [0x00C0] = "DfuControlLegacy", [0x00C1] = "DfuControlUnsigned",
        [0x00C2] = "DfuControlSigned", [0x00C3] = "DfuControlSecure", [0x00D0] = "Dfu",
        [0x1000] = "BatteryStatus", [0x1001] = "BatteryVoltage", [0x1004] = "UnifiedBattery", [0x1010] = "ChargingControl",
        [0x1300] = "LedControl", [0x1802] = "DeviceReset", [0x1803] = "GpioAccess", [0x1805] = "OobState",
        [0x1806] = "ConfigurableDeviceProperties", [0x1814] = "ChangeHost", [0x1815] = "HostsInfo", [0x1890] = "RfTest",
        [0x1981] = "BacklightV1", [0x1982] = "Backlight", [0x1B00] = "ReprogControls", [0x1B04] = "ReprogControlsV4",
        [0x1D4B] = "WirelessDeviceStatus", [0x1DF3] = "EquadDjDebugInfo", [0x1E00] = "EnableHiddenFeatures",
        [0x1E22] = "SpiDirectAccess", [0x1EB0] = "TdeAccessToNvm", [0x1F20] = "AdcMeasurement",
        [0x2200] = "MousePointer", [0x2201] = "AdjustableDpi", [0x2202] = "ExtendedAdjustableDpi",
        [0x2205] = "PointerMotionScaling", [0x2230] = "SensorAngleSnapping", [0x2240] = "SurfaceTuning",
        [0x40A0] = "FnInversion", [0x40A2] = "NewFnInversion", [0x40A3] = "FnInversionWithDefault",
        [0x4100] = "Encryption", [0x4220] = "LockKeyState", [0x4521] = "DisableKeys", [0x4522] = "DisableKeysByUsage",
        [0x4530] = "DualPlatform", [0x8010] = "GKeys", [0x8020] = "MKeys", [0x8030] = "MacroRecord",
        [0x8040] = "BrightnessControl", [0x8060] = "ReportRate", [0x8061] = "ExtendedReportRate",
        [0x8070] = "ColorLedEffects", [0x8071] = "RgbEffects", [0x8080] = "PerKeyLighting", [0x8081] = "PerKeyLightingV2",
        [0x8090] = "ModeStatus", [0x8100] = "OnboardProfiles", [0x8110] = "MouseButtonSpy", [0x8111] = "LatencyMonitoring",
        [0x8120] = "GamingAttachments", [0x8123] = "ForceFeedback", [0x8300] = "Sidetone", [0x8310] = "Equalizer",
        [0x8320] = "HeadsetOut",
    };

    /// <summary>Firmware update, manufacturing and raw-memory features. OpenHub never calls these.</summary>
    static readonly HashSet<ushort> Denied =
        [0x00C0, 0x00C1, 0x00C2, 0x00C3, 0x00D0, 0x1802, 0x1803, 0x1805, 0x1806, 0x1890, 0x1DF3, 0x1E00, 0x1E22, 0x1EB0];

    public static string NameOf(ushort id) => Names.TryGetValue(id, out var name) ? name : $"Unknown_{id:X4}";
    public static bool IsDenied(ushort id) => Denied.Contains(id);
}
