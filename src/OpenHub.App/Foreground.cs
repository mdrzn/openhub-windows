using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenHub.App;

sealed class Foreground : IDisposable
{
    delegate void Callback(nint hook, uint type, nint hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint first, uint last, nint mod, Callback callback, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    readonly Callback callback;
    readonly nint hook;
    public Foreground(Action changed)
    {
        callback = (_, _, _, _, _, _, _) => changed();
        hook = SetWinEventHook(3, 3, 0, callback, 0, 0, 0);
        if (hook == 0) throw new InvalidOperationException("Foreground hook unavailable");
    }
    public static string Current()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName + ".exe";
        }
        catch (Exception) { return ""; }
    }
    public void Dispose() => UnhookWinEvent(hook);
}
