using System.Runtime.InteropServices;
using OpenHub.Core.Profiles;

namespace OpenHub.App;

static class G733Audio
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator { void EnumAudioEndpoints(int flow, uint state, out Collection items); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection { void GetCount(out uint count); void Item(uint index, out Endpoint item); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint
    {
        void Activate(ref Guid iid, uint cls, nint args, [MarshalAs(UnmanagedType.Interface)] out Volume result);
        void OpenPropertyStore(uint flags, out Store store);
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid id; public uint index; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct Variant { [FieldOffset(0)] public ushort type; [FieldOffset(8)] public nint ptr; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Store { void A(); void B(); void GetValue(ref Key key, out Variant value); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface Volume
    {
        void RegisterControlChangeNotify([MarshalAs(UnmanagedType.Interface)] IVolumeCallback callback);
        void UnregisterControlChangeNotify([MarshalAs(UnmanagedType.Interface)] IVolumeCallback callback);
        void C(); void D();
        void SetMasterVolumeLevelScalar(float value, ref Guid context);
        void F(); void GetMasterVolumeLevelScalar(out float value);
        void H(); void I(); void J(); void K(); void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
    static string Name(Endpoint device)
    {
        device.OpenPropertyStore(0, out var store);
        try
        {
            var key = new Key { id = new("a45c254e-df1c-4efd-8020-67d146a850e0"), index = 14 };
            store.GetValue(ref key, out var v);
            try { return v.type == 31 ? Marshal.PtrToStringUni(v.ptr) ?? "" : ""; }
            finally { PropVariantClear(ref v); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }
    internal static Volume Find(bool playback,string model="G733")
    {
        var enumerator = (Enumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new("bcde0395-e52f-467c-8e3d-c4579291692e"))!)!;
        Collection? list = null;
        List<Endpoint> devices = [];
        try
        {
            enumerator.EnumAudioEndpoints(playback ? 0 : 1, 1, out list);
            list.GetCount(out uint count);
            for (uint i = 0; i < count; i++) { list.Item(i, out var device); devices.Add(device); }
            var matches = devices.Where(d => Name(d).Contains(model, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException($"One active {model} audio endpoint is required.");
            var id = typeof(Volume).GUID;
            matches[0].Activate(ref id, 23, 0, out var volume);
            return volume;
        }
        finally
        {
            foreach (var device in devices) Marshal.ReleaseComObject(device);
            if (list != null) Marshal.ReleaseComObject(list);
            Marshal.ReleaseComObject(enumerator);
        }
    }

}

sealed class MicrophoneSettings : IDeviceSettings
{
    readonly G733Audio.Volume volume = G733Audio.Find(playback: false);
    public bool Muted { get { volume.GetMute(out var v); return v; } }
    public void UnmuteWindows()
    {
        var context = Guid.NewGuid();
        volume.SetMute(false, ref context);
        if (Muted) throw new InvalidOperationException("Windows microphone remains muted.");
    }
    public IReadOnlyList<SettingRange> Read()
    {
        volume.GetMasterVolumeLevelScalar(out var value);
        return [new("Mic level", 0, 100, 1, 50, false, new((int)Math.Round(value * 100)))];
    }
    public void Apply(string name, DeviceValue value)
    {
        if (name != "Mic level" || value.Number is < 0 or > 100) throw new ArgumentException();
        var context = Guid.Empty;
        volume.SetMasterVolumeLevelScalar(value.Number / 100f, ref context);
    }
    public void Dispose() => Marshal.ReleaseComObject(volume);
}
