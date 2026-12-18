using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace OpenHub.App;

public partial class VolumeOsd : Window
{
    [DllImport("user32.dll")] static extern nint GetWindowLongPtrW(nint h, int index);
    [DllImport("user32.dll")] static extern nint SetWindowLongPtrW(nint h, int index, nint value);
    readonly DispatcherTimer expiry = new() { Interval = TimeSpan.FromMilliseconds(1850) };

    public VolumeOsd()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT
            SetWindowLongPtrW(hwnd, -20, GetWindowLongPtrW(hwnd, -20) | 0x080000A0);
        };
        expiry.Tick += (_, _) => { expiry.Stop(); Hide(); };
        Closed += (_, _) => expiry.Stop();
    }

    public void Display(int percent, bool muted)
    {
        expiry.Stop();
        Value.Text = $"{percent}%";
        Bar.Width = 165 * percent / 100.0;
        Bar.Opacity = muted ? .35 : 1;
        Device.Text = muted ? "G733   ·   Muted" : "G733";
        Glyph.Text = muted ? "\uE74F" : "\uE7F6";
        if (!IsVisible)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - Width) / 2;
            Top = area.Top + 48;
            Show();
        }
        expiry.Start();
    }
}
