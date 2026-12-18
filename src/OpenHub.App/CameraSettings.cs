using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using OpenHub.Core.Profiles;

namespace OpenHub.App;

/// <summary>DirectShow property controls. Never creates a preview graph or captures frames.</summary>
sealed class CameraSettings : IDeviceSettings
{
    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator(ref Guid category, out IEnumMoniker enumerator, int flags);
    }

    [ComImport, Guid("C6E13370-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Control
    {
        [PreserveSig] int GetRange(int id, out int min, out int max, out int step, out int def, out int caps);
        void Set(int id, int value, int flags);
        [PreserveSig] int Get(int id, out int value, out int flags);
    }

    [ComImport, Guid("C6E13360-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ProcAmp
    {
        [PreserveSig] int GetRange(int id, out int min, out int max, out int step, out int def, out int caps);
        void Set(int id, int value, int flags);
        [PreserveSig] int Get(int id, out int value, out int flags);
    }

    internal static bool Present()
    {
        try { return Find(true) is true; }
        catch { return false; }
    }

    static object Find(bool presenceOnly = false)
    {
        var factory = (ICreateDevEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86"))!)!;
        var category = new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
        List<IMoniker> items = [];
        IEnumMoniker? devices = null;
        try
        {
            if (factory.CreateClassEnumerator(ref category, out devices, 0) == 0)
            {
                IMoniker[] row = new IMoniker[1];
                while (devices.Next(1, row, 0) == 0) items.Add(row[0]);
            }
            var matches = items.Where(m =>
            {
                m.GetDisplayName(null!, null, out var path);
                return path.Contains($"vid_046d&pid_{OpenHub.Core.DeviceCatalog.C920:x4}", StringComparison.OrdinalIgnoreCase);
            }).ToArray();
            if (presenceOnly) return matches.Length > 0;
            if (matches.Length != 1) throw new InvalidOperationException("Connect exactly one Logitech C920 (046D:082D).");
            var iid = new Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770");
            matches[0].BindToObject(null!, null, ref iid, out var filter);
            return filter;
        }
        finally
        {
            foreach (var m in items) Marshal.ReleaseComObject(m);
            if (devices != null) Marshal.ReleaseComObject(devices);
            Marshal.ReleaseComObject(factory);
        }
    }

    readonly object filter = Find();
    internal object Source => filter;
    static readonly Dictionary<string, (bool Lens, int Id)> Fields = new()
    {
        ["Zoom"] = (true, 3),
        ["Focus"] = (true, 6),
        ["Exposure"] = (true, 4),
        ["Pan"] = (true, 0),
        ["Tilt"] = (true, 1),
        ["Brightness"] = (false, 0),
        ["Contrast"] = (false, 1),
        ["Saturation"] = (false, 3),
        ["Sharpness"] = (false, 4),
        ["White balance"] = (false, 7),
        ["Gain"] = (false, 9)
    };

    public IReadOnlyList<SettingRange> Read()
    {
        List<SettingRange> list = [];
        foreach (var (name, spec) in Fields)
        {
            int min, max, step, def, caps, val, flags;
            if (spec.Lens && filter is Control lens)
            {
                if (lens.GetRange(spec.Id, out min, out max, out step, out def, out caps) != 0 ||
                    lens.Get(spec.Id, out val, out flags) != 0) continue;
            }
            else if (!spec.Lens && filter is ProcAmp proc)
            {
                if (proc.GetRange(spec.Id, out min, out max, out step, out def, out caps) != 0 ||
                    proc.Get(spec.Id, out val, out flags) != 0) continue;
            }
            else continue;
            if ((caps & 2) == 0 || min >= max || val < min || val > max) continue;
            list.Add(new(name, min, max, Math.Max(1, step), def, (caps & 1) != 0, new(val, (flags & 1) != 0)));
        }
        return list;
    }
    public void Apply(string name, DeviceValue value)
    {
        var spec = Fields[name];
        if (spec.Lens) ((Control)filter).Set(spec.Id, value.Number, value.Automatic ? 1 : 2);
        else ((ProcAmp)filter).Set(spec.Id, value.Number, value.Automatic ? 1 : 2);
    }
    public void Dispose() => Marshal.ReleaseComObject(filter);
}
