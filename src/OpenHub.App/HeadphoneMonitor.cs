using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.IO;

namespace OpenHub.App;

// IAudioEndpointVolumeCallback, registered only on the active G733 playback endpoint.
[ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IVolumeCallback
{
    [PreserveSig] int OnNotify(nint data);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class VolumeCallback : IVolumeCallback
{
    internal Action? Change;
    public int OnNotify(nint data)
    {
        try { Change?.Invoke(); } catch { /* Never propagate an exception into Core Audio. */ }
        return 0;
    }
}

sealed class HeadphoneMonitor : IDisposable
{
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    readonly DispatcherTimer health = new() { Interval = TimeSpan.FromSeconds(15) };
    readonly string disabled = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenHub", "g733-overlay.disabled");
    readonly VolumeCallback callback = new();
    G733Audio.Volume? output;
    VolumeOsd? osd;
    (int Percent, bool Muted)? previous;
    int posted;
    bool closed;
    public bool Enabled { get; private set; }
    public bool Available => output != null;

    public HeadphoneMonitor()
    {
        Enabled = !File.Exists(disabled);
        callback.Change = Notify;
        health.Tick += (_, _) => Check(false);
        Check(false);
        health.Start();
    }

    // Coalesce bursts. COM access and window lifetime stay on the UI thread.
    void Notify()
    {
        if (Interlocked.Exchange(ref posted, 1) != 0) return;
        ui.BeginInvoke(() => { Interlocked.Exchange(ref posted, 0); Check(true); });
    }

    void Check(bool notify)
    {
        if (closed) return;
        try
        {
            if (output == null)
            {
                output = G733Audio.Find(playback: true);
                output.RegisterControlChangeNotify(callback);
            }
            output.GetMasterVolumeLevelScalar(out float level);
            output.GetMute(out bool muted);
            var next = (Math.Clamp((int)Math.Round(level * 100), 0, 100), muted);
            var changed = previous != null && previous != next;
            previous = next;
            if (notify && changed && Enabled) ShowCurrent();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or InvalidCastException)
        {
            Disconnect();
        }
    }

    public void SetEnabled(bool value)
    {
        try
        {
            if (value) File.Delete(disabled);
            else { Directory.CreateDirectory(Path.GetDirectoryName(disabled)!); File.WriteAllText(disabled, "off"); }
            Enabled = value;
            if (!value) osd?.Hide();
            else Preview();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Preview() { Check(false); ShowCurrent(); }
    void ShowCurrent()
    {
        if (previous is { } v) (osd ??= new VolumeOsd()).Display(v.Percent, v.Muted);
    }

    void Disconnect()
    {
        previous = null;
        if (output == null) return;
        try { output.UnregisterControlChangeNotify(callback); }
        catch (COMException) { }
        Marshal.ReleaseComObject(output);
        output = null;
    }

    public void Dispose()
    {
        closed = true;
        health.Stop();
        callback.Change = null;
        Disconnect();
        osd?.Close();
    }
}
