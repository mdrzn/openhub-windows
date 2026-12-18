using Binding = OpenHub.Core.Input.Binding;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using OpenHub.Core;
using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Input;
using OpenHub.Hid;

namespace OpenHub.App;

sealed class WindowsKeys : IKeyOutput
{
    [StructLayout(LayoutKind.Sequential)]
    struct KeyData { public ushort Key, Scan; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public KeyData Data; [FieldOffset(20)] public uint MouseFlags; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, Input[] batch, int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);

    public void Send(byte key, bool down)
    {
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("Windows x64 required.");
        if (down && GetAsyncKeyState(key) < 0) throw new InvalidOperationException("Key already pressed");
        uint flags = key is >= 33 and <= 40 or 44 or 45 or 46 or 91 or >= 173 and <= 179 ? 1u : 0u;
        if (!down) flags |= 2;
        var item = new Input { Type = 1, Data = new KeyData { Key = key, Flags = flags } };
        if (key is 1 or 2 or 4)
        {
            uint click = key switch { 1 => 2u, 2 => 8u, _ => 32u };
            item = new Input { Type = 0, MouseFlags = down ? click : click * 2 };
        }
        if (SendInput(1, [item], Marshal.SizeOf<Input>()) != 1) throw new InvalidOperationException("Windows blocked this shortcut.");
    }
}

/// <summary>Bindings are only armed by an explicit action. No keyboard hook or key history.</summary>
sealed class Shortcuts : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    readonly Dictionary<int, Binding> registered = [];
    readonly Dictionary<string, Binding> mouseBindings = [];
    readonly HashSet<int> held = [];
    readonly DispatcherTimer release = new() { Interval = TimeSpan.FromMilliseconds(20) };
    readonly HwndSource source;
    readonly Action<string> status;
    readonly Func<bool> currentProfile;
    readonly Controller hardware;
    bool ready;
    readonly MacroPlayer player = new(new WindowsKeys());
    readonly GHubDetector ghub = GHubDetector.ForThisMachine();
    HidSharpTransport? transport;
    HidppDevice? mouse;
    CancellationTokenSource? active;
    Task playback = Task.CompletedTask;
    Binding? running;
    bool closed;

    public Shortcuts(nint handle, Action<string> message, Func<bool> profile, Controller controller)
    {
        status = message; currentProfile = profile; hardware = controller;
        source = HwndSource.FromHwnd(handle) ?? throw new InvalidOperationException("Window handle unavailable");
        source.AddHook(Hook);
        release.Tick += (_, _) =>
        {
            foreach (var id in held.ToArray())
                if (WindowsKeys.GetAsyncKeyState(id) >= 0) { held.Remove(id); Edge(registered[id], false); }
            if (held.Count == 0) release.Stop();
        };
    }

    public async Task Arm(Binding[] bindings)
    {
        Binding.Validate(bindings);
        foreach (var b in bindings)
        {
            if (b.Trigger.StartsWith('F'))
            {
                int id = MacroStep.Code(b.Trigger);
                if (!RegisterHotKey(source.Handle, id, 0x4000, (uint)id))
                    throw new InvalidOperationException($"{b.Trigger} is in use. No shortcuts enabled.");
                registered.Add(id, b);
            }
            else mouseBindings.Add(b.Trigger, b);
        }
        if (mouseBindings.Count == 0) { ready = true; return; }
        var devices = HidppEnumerator.Find().Where(d => d.ProductId == 0xc08b).ToArray();
        if (devices.Length != 1) throw new InvalidOperationException("One G502 HERO is required.");
        transport = new HidSharpTransport(devices[0].Device);
        mouse = new HidppDevice(transport, 0xff);
        byte index = await Discovery.GetFeatureIndexAsync(mouse, 0x8110);
        if (closed) return;
        if (index == 0 || (await mouse.CallAsync(index, 0))[0] != 11) throw new InvalidOperationException("G502 reporting unavailable.");
        if (closed) return;
        var decoder = new OpenHub.Core.Features.MouseButtons(0xff, index);
        mouse.Notification += msg =>
        {
            foreach (var change in decoder.Decode(msg))
                if (mouseBindings.TryGetValue($"G502 bit {change.Number - 1}", out var b))
                    source.Dispatcher.BeginInvoke(() => Edge(b, change.Down));
        };
        ready = true;
    }

    nint Hook(nint window, int message, nint param, nint data, ref bool handled)
    {
        if (message == 0x312 && registered.TryGetValue((int)param, out var binding))
        {
            handled = true;
            if (held.Add((int)param)) { Edge(binding, true); release.Start(); }
        }
        return 0;
    }

    async void Edge(Binding b, bool down)
    {
        if (closed || !ready) return;
        if (!down)
        {
            if (b == running && b.Mode is "Repeat" or "Hold") Cancel();
            return;
        }
        if (active != null && running == b && b.Mode == "Toggle") { Cancel(); return; }
        Cancel();
        if (ghub.IsRunning || !currentProfile()) return;
        var window = GetForegroundWindow();
        if (window == 0 || window == source.Handle) return;
        GetWindowThreadProcessId(window, out uint pid);
        if (pid == Environment.ProcessId) return;
        using var cts = new CancellationTokenSource();
        active = cts; running = b;
        try
        {
            long check = Environment.TickCount64;
            bool Valid()
            {
                if (closed || GetForegroundWindow() != window) return false;
                if (Environment.TickCount64 < check) return true;
                check = Environment.TickCount64 + 250;
                return !ghub.IsRunning;
            }
            if (b.DpiLevels() is { } levels)
            {
                var cycle = hardware.CycleDpi(levels, cts.Token);
                playback = cycle;
                var dpi = await cycle;
                if (!closed) status($"G9 · {dpi} DPI");
                return;
            }
            playback = player.Run(b, Valid, cts.Token);
            await playback;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!closed) status(ex.Message); }
        finally { if (active == cts) { active = null; running = null; } }
    }

    public void Cancel() => active?.Cancel();
    public void Dispose()
    {
        if (closed) return;
        closed = true;
        Cancel();
        release.Stop();
        foreach (var id in registered.Keys) UnregisterHotKey(source.Handle, id);
        source.RemoveHook(Hook);
        mouse?.Dispose(); transport?.Dispose();
    }

    public async Task Drain()
    {
        Dispose();
        try { await playback; } catch (Exception) {/* reported by Edge */}
    }
}
