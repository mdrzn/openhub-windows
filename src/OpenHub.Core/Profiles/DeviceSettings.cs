namespace OpenHub.Core.Profiles;

public sealed record DeviceValue(int Number, bool Automatic = false);
public sealed record SettingRange(string Name, int Min, int Max, int Step, int Default, bool CanAuto, DeviceValue Current)
{
    public DeviceValue Checked(DeviceValue value)
    {
        if (value.Automatic && !CanAuto) throw new InvalidDataException($"{Name} cannot use automatic mode.");
        if (Step <= 0 || value.Number < Min || value.Number > Max || ((long)value.Number - Min) % Step != 0)
            throw new InvalidDataException($"{Name} must be {Min} to {Max} in steps of {Step}.");
        return value;
    }
}

public interface IDeviceSettings : IDisposable
{
    IReadOnlyList<SettingRange> Read();
    void Apply(string name, DeviceValue value);
}

/// <summary>Manual adjustments only. Validate every value before sending the first command.</summary>
public sealed class Adjustment(IDeviceSettings device)
{
    readonly Dictionary<string, DeviceValue> initial = new();
    public void Set(IReadOnlyDictionary<string, DeviceValue> changes)
    {
        var ranges = device.Read().ToDictionary(x => x.Name);
        foreach (var (name, value) in changes)
        {
            if (!ranges.TryGetValue(name, out var r)) throw new InvalidDataException($"Unavailable setting: {name}");
            r.Checked(value);
        }
        var written = new Stack<string>();
        try
        {
            foreach (var (name, value) in changes)
            {
                var old = ranges[name].Current;
                if (old == value || old.Automatic && value.Automatic) continue;
                initial.TryAdd(name, old);
                written.Push(name);
                device.Apply(name, value);
            }
        }
        catch (Exception failure)
        {
            List<Exception> errors = [failure];
            foreach (var key in written)
                try { device.Apply(key, ranges[key].Current); } catch (Exception e) { errors.Add(e); }
            if (errors.Count > 1) throw new AggregateException("Some settings could not be restored. Check the device.", errors);
            throw;
        }
    }
    public void Restore()
    {
        Set(new Dictionary<string, DeviceValue>(initial));
        initial.Clear();
    }
}
