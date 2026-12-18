using OpenHub.Core.Profiles;
namespace OpenHub.Core.Tests;

public class DeviceSettingsTests
{
    sealed class Stub : IDeviceSettings
    {
        public int Writes;
        public bool Fail;
        public Dictionary<string, DeviceValue> State = new() { ["Zoom"] = new(10), ["Focus"] = new(25, true) };
        public IReadOnlyList<SettingRange> Read() => [new("Zoom", 0, 100, 5, 10, false, State["Zoom"]), new("Focus", 0, 100, 1, 25, true, State["Focus"])];
        public void Apply(string name, DeviceValue v)
        {
            Writes++;
            if (Fail && name == "Focus") { Fail = false; throw new IOException(); }
            State[name] = v;
        }
        public void Dispose() { }
    }

    [Fact]
    public void RollbackOnDriverError()
    {
        var device = new Stub { Fail = true };
        var a = new Adjustment(device);
        Assert.Throws<IOException>(() => a.Set(new Dictionary<string, DeviceValue> { { "Zoom", new(80) }, { "Focus", new(50) } }));
        Assert.Equal(10, device.State["Zoom"].Number);
        Assert.True(device.State["Focus"].Automatic);
    }

    [Fact]
    public void UndoReturnsToOriginal()
    {
        var device = new Stub();
        var a = new Adjustment(device);
        a.Set(new Dictionary<string, DeviceValue> { { "Focus", new(50) } });
        a.Set(new Dictionary<string, DeviceValue> { { "Focus", new(40) } });
        a.Restore();
        Assert.Equal(new DeviceValue(25, true), device.State["Focus"]);
    }

    [Fact]
    public void ValidateBeforeWriting()
    {
        var device = new Stub();
        var a = new Adjustment(device);
        Assert.Throws<InvalidDataException>(() => a.Set(new Dictionary<string, DeviceValue> { { "Focus", new(34) }, { "Zoom", new(53) } }));
        Assert.Equal(0, device.Writes);
    }
}
