using System.IO;
using Microsoft.Win32;
using OpenHub.Core.Features;

namespace OpenHub.App;

public partial class MainWindow
{
    static string PlanFile=>Path.Combine(Folder,"g560-schedule.json");
    BassPlan bassPlan=ReadPlan();
    public string AutoBassLabel=>$"Auto · 09–23 {bassPlan.Day}% / 23–09 {bassPlan.Night}%";
    static BassPlan ReadPlan()
    {
        try{
            var plan=System.Text.Json.JsonSerializer.Deserialize<BassPlan>(File.ReadAllText(PlanFile));
            if(plan!=null){plan.At(default);return plan;}
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException){}
        return new(70,35);
    }
    void SaveBassPlan(BassPlan next)
    {
        next.At(default);
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PlanFile+".tmp",System.Text.Json.JsonSerializer.Serialize(next));
        File.Move(PlanFile+".tmp",PlanFile,true);
        bassPlan=next;
    }
    static string BassFile => Path.Combine(Folder, "g560-bass.txt");
    CancellationTokenSource? bassRun;
    public string BassMode { get; private set; } = LoadBass();
    public string BassState { get; private set; } = "Idle";
    static string LoadBass()
    {
        try
        {
            var value = File.ReadAllText(BassFile).Trim();
            if (value=="Auto" || byte.TryParse(value,out var n) && n<=100)return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return "Off";
    }

    public void ChooseBass(string mode)
    {
        if(mode is not ("Auto" or "Off") && (!byte.TryParse(mode,out var amount) || amount>100))throw new ArgumentException("Bass must be 0–100%");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(BassFile + ".tmp", mode);
        File.Move(BassFile + ".tmp", BassFile, true);
        BassMode = mode;
        bassRun?.Cancel();
        ApplyBass();
        RefreshAudioTools();
    }

    async void ApplyBass()
    {
        if (inspect || !enabled || quitting || releasing || BassMode == "Off") { BassState = "Idle"; return; }
        if (bassRun != null) return;
        using var cts = new CancellationTokenSource();
        bassRun = cts;
        byte level = BassMode == "Auto" ? bassPlan.At(TimeOnly.FromDateTime(DateTime.Now)) : byte.Parse(BassMode);
        try
        {
            var actual = await Task.Run(() => hardware.SetBass(level, cts.Token));
            BassState = actual + "%";
        }
        catch (OperationCanceledException) { }
        catch (Exception) { BassState = "Unavailable · will retry"; }
        finally
        {
            bassRun = null;
            studioRefresh?.Invoke();
            RefreshAudioTools();
            if (!quitting && !releasing) PublishStatus();
            if (cts.IsCancellationRequested && enabled && !releasing) ApplyBass();
        }
    }

    public async Task<string> MaintenanceInfo()
    {
        var firmware = await Task.Run(() => hardware.Firmware());
        var lines = new List<string> { "Firmware · HID++" };
        lines.AddRange(firmware);
        lines.Add("\nInstalled Windows drivers");
        var drivers = new HashSet<string>();
        using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        if (usb != null)
        foreach (var key in usb.GetSubKeyNames().Where(k => k.StartsWith("VID_046D&PID_", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var model = usb.OpenSubKey(key);
                if (model == null) continue;
                foreach (var inst in model.GetSubKeyNames())
                {
                    using var device = model.OpenSubKey(inst);
                    if (device?.GetValue("Driver") is not string path) continue;
                    using var driver = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + path);
                    if (driver?.GetValue("DriverDesc") is not string name ||
                        !new[]{"G733","G560","G502","G512","C920"}.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase))) continue;
                    drivers.Add($"{name}   {driver.GetValue("DriverVersion")}   {driver.GetValue("InfPath")}");
                }
            }
            catch (UnauthorizedAccessException) { }
        }
        lines.AddRange(drivers.Count > 0 ? drivers.Order().ToArray() : ["Check Device Manager"]);
        lines.Add("\nCheck firmware updates manually in G HUB after releasing devices.");
        return string.Join(Environment.NewLine, lines);
    }
}
