using System.Drawing;
using System.Windows.Forms;
namespace OpenHub.App;

sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon icon;
    readonly Icon mark;

    public TrayIcon(MainWindow window, HeadphoneMonitor headphones)
    {
        window.AttachVolumeMonitor(headphones);
        void Open() { window.Show(); window.WindowState = System.Windows.WindowState.Normal; window.Activate(); }
        var menu = new ContextMenuStrip();
        var summary = menu.Items.Add("Preview");
        summary.Enabled = false;
        menu.Items.Add("OpenHub", null, (_, _) => Open());
        var overlay = new ToolStripMenuItem("G733 volume overlay") { CheckOnClick = true, Checked = headphones.Enabled };
        overlay.Click += (_, _) => { headphones.SetEnabled(overlay.Checked); overlay.Checked = headphones.Enabled; };
        menu.Opening += (_, _) => overlay.Checked = headphones.Enabled;
        menu.Items.Add(overlay);
        var preview = menu.Items.Add("Show G733 volume", null, (_, _) => headphones.Preview());
        var bass = new ToolStripMenuItem("G560 subwoofer");
        menu.Items.Add(bass);
        foreach (var (mode, label) in new[] { ("Auto", "Auto · 09–23 70% / 23–09 35%"), ("70", "Fixed · 70%"), ("35", "Fixed · 35%"), ("Off", "Stop adjusting · keep current level") })
        {
            var choice = new ToolStripMenuItem(label);
            choice.Click += (_, _) =>
            {
                try { window.ChooseBass(mode); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "OpenHub"); }
            };
            bass.DropDownItems.Add(choice);
            menu.Opening += (_, _) => { choice.Checked = window.BassMode == mode; if(mode=="Auto")choice.Text=window.AutoBassLabel; };
        }
        menu.Opening += (_, _) => bass.Text = $"G560 subwoofer · {window.BassState}";
        var center = menu.Items.Add("Firmware Center", null, (_, _) => window.OpenFirmware());
        menu.Opening += (_, _) => center.Text = window.FirmwareLabel;
        menu.Items.Add("Logitech G HUB support", null, (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.logitechg.com/en-us/software/guides/g-hub-basics") { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "OpenHub"); }
        });
        var micItem = menu.Items.Add("G733 microphone");
        menu.Opening += (_, _) =>
        {
            try
            {
                using var mic = new MicrophoneSettings();
                micItem.Enabled = mic.Muted;
                micItem.Text = micItem.Enabled ? "G733 · Unmute in Windows…" : "G733 · Windows input enabled";
            }
            catch { micItem.Enabled = false; micItem.Text = "G733 · Microphone unavailable"; }
        };
        micItem.Click += (_, _) =>
        {
            if (MessageBox.Show("Enable the G733 microphone in Windows? Active calls may hear you. The headset button remains independent.",
                "OpenHub", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { using var mic = new MicrophoneSettings(); mic.UnmuteWindows(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "OpenHub"); }
        };
        var stop = menu.Items.Add("Stop shortcuts", null, async (_, _) => await window.StopShortcuts());
        var release = menu.Items.Add("Release devices", null, async (_, _) => await window.ReleaseAll());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, async (_, _) => await window.Quit());
        menu.Opening += (_, _) => { summary.Text = window.Summary; preview.Enabled = headphones.Available; stop.Enabled = window.Armed; release.Enabled = window.CanRelease; };
        using var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/OpenHub.ico")).Stream;
        using var source = new Icon(resource, SystemInformation.SmallIconSize);
        mark = (Icon)source.Clone();
        icon = new NotifyIcon { Icon = mark, Text = "OpenHub", ContextMenuStrip = menu, Visible = true };
        window.NewListing += models => icon.ShowBalloonTip(5000, "OpenHub · Firmware Center", "New Logitech listing for " + models + ". Review before updating.", ToolTipIcon.Info);
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Open(); };
    }
    public void Dispose() { icon.Visible = false; icon.ContextMenuStrip?.Dispose(); icon.Dispose(); mark.Dispose(); }
}
