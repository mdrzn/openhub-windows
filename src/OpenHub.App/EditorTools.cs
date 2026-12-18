using MouseButtons = OpenHub.Core.Features.MouseButtons;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using OpenHub.Core.Features;
using OpenHub.Core.Input;
using OpenHub.Core.Profiles;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Color = System.Windows.Media.Color;
using Binding = OpenHub.Core.Input.Binding;
using Brushes = System.Windows.Media.Brushes;
using CheckBox = System.Windows.Controls.CheckBox;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly ShortcutDraft bindings = new();
    Shortcuts? shortcuts;
    bool armed;
    KeyPaint? custom;
    Profile? mapped;

    void Page(object sender, RoutedEventArgs args)
    {
        UpdateShortcutState();
        bool mouse = currentDevice == "G502";
        bool keyboard = currentDevice == "G512";
        bool shortcutsVisible = sender == ShortcutPage;
        bool overview = sender == MousePage;
        MousePanel.Visibility = ShowIf(mouse && overview);
        Product.Visibility = ShowIf(keyboard && overview || currentDevice=="C920");
        LightPanel.Visibility = ShowIf(!keyboard && !shortcutsVisible && (mouse ? !overview : currentDevice != "C920"));
        ShortcutPanel.Visibility = ShowIf(shortcutsVisible);
        if(shortcutsVisible) ShowAssignmentMap();
        KeyboardTools.Visibility = ShowIf(keyboard && overview);
        BoardHint.Visibility=ShowIf(keyboard);
        ProductHelp.Visibility=ShowIf(!keyboard);
        DeviceCard.Padding=keyboard ? new Thickness(18,12,18,12) : new Thickness(20,18,20,18);
        DeviceCard.Margin=new Thickness(0,0,0,keyboard ? 10 : 14);
        MousePage.Content=keyboard ? "Lighting" : "Overview";
        foreach (var button in new[] {LightPage, ShortcutPage, MousePage})
        {
            bool selected = sender == button;
            button.Background = (System.Windows.Media.Brush)Resources[selected ? "Accent" : "Inactive"];
            button.Foreground = selected ? Brushes.Black : Brushes.White;
        }
        if (mouse && overview && editing >= 0) MouseSummary(draft[editing]);
        if (!mouse || !overview) listening?.Cancel();
        Workspace.ScrollToTop(); previewSuspended=false; DrawZones(); LightingChanged();
    }

    void FillTools(Profile p)
    {
        LoadBoard(p);
        bindings.Load(p.Bindings);
        if(ShortcutPanel.Visibility==Visibility.Visible) ShowAssignmentMap();
        DpiSteps.Children.Clear();
        foreach(var value in p.Bindings.Select(b=>b.DpiLevels()).FirstOrDefault(v=>v!=null)??new[]{400,800,1600,3200})
        {
            var step=new Button{Content=value.ToString(),Margin=new Thickness(0,0,5,4),Padding=new Thickness(10,5,10,5)};
            step.Click+=(_,_)=>Dpi.Text=value.ToString();
            DpiSteps.Children.Add(step);
        }
        MouseSummary(p);
    }

    void UpdateShortcutState()
    {
        ShortcutState.Text=inspect?"Read only · no input sent":
            armed?$"Shortcuts on  ·  {active}":"Shortcuts off  ·  Enable control and arm shortcuts";
    }

    void OpenShortcut(int bit)
    {
        selectedTrigger=$"G502 bit {bit}";
        Page(ShortcutPage,new RoutedEventArgs());
    }

    async void ArmClick(object sender, RoutedEventArgs e)
    {
        if (armed) { await Disarm(); Status.Text = "Shortcuts disabled."; return; }
        if (!enabled || busy || listening != null || ghub.IsRunning) return;
        armed = true;
        Arm.Content = "Stop shortcuts"; UpdateShortcutState();
        PublishStatus();
        await SyncBindings(saved.Select(OpenHub.App.Foreground.Current()));
    }

    async Task Disarm()
    {
        armed = false;
        Arm.Content = "Arm shortcuts"; UpdateShortcutState();
        var old = shortcuts;
        shortcuts = null; mapped = null;
        if (old != null) await old.Drain();
        PublishStatus();
    }

    // A lighting-only save preserves the exact binding array. Keep shortcuts armed.
    static bool SameBindings(Profile? current, Profile profile) =>
        current!=null && current.Exe==profile.Exe && ReferenceEquals(current.Bindings,profile.Bindings);

    async Task SyncBindings(Profile profile)
    {
        if (!armed || SameBindings(mapped,profile) || !enabled) return;
        var old = shortcuts;
        shortcuts = null;
        mapped = profile;
        if (old != null) await old.Drain();
        if (!armed || !SameBindings(mapped,profile) || !enabled || profile.Bindings.Length == 0) return;
        var handler = new Shortcuts(new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle(), text => Status.Text = text,
            () => enabled && armed && SameBindings(saved.Select(OpenHub.App.Foreground.Current()),profile), hardware);
        shortcuts = handler;
        try
        {
            await handler.Arm(profile.Bindings);
            if (shortcuts == handler) Status.Text = $"Active shortcuts · {profile.Name} · {profile.Bindings.Length}";
        }
        catch (Exception ex)
        {
            if (shortcuts == handler) { await Disarm(); Status.Text = ex.Message; }
        }
    }

    CancellationTokenSource? listening;
    async void ListenClick(object sender, RoutedEventArgs e)
    {
        if (listening != null) { listening.Cancel(); return; }
        if (armed) await Disarm();
        Listen.Content = "Stop test";
        Highlight(-1, false);
        LastButton.Text = "Listening…";
        DpiTrace.Text = "";
        Signal.Text = "";
        Arm.IsEnabled = false;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        listening = cts;
        var history = new Queue<string>();
        try
        {
            var devices = OpenHub.Hid.HidppEnumerator.Find().Where(d => d.ProductId == 0xc08b).ToArray();
            if (devices.Length != 1) throw new InvalidOperationException("Connect one G502 HERO.");
            using var transport = new OpenHub.Hid.HidSharpTransport(devices[0].Device);
            using var device = new OpenHub.Core.Hidpp.HidppDevice(transport, 0xff);
            byte index = await OpenHub.Core.Hidpp.Discovery.GetFeatureIndexAsync(device, 0x8110);

            var decoder = new OpenHub.Core.Features.MouseButtons(0xff, index);
            bool sample = false;
            var trace = new Queue<int>();
            var owner = ghub.IsRunning ? "G HUB active" : "G HUB off";
            byte dpiIndex = await OpenHub.Core.Hidpp.Discovery.GetFeatureIndexAsync(device, OpenHub.Core.Hidpp.FeatureIds.AdjustableDpi);
            var sensor = dpiIndex == 0 ? null : new AdjustableDpi(device, dpiIndex);
            int before = sensor == null ? 0 : await sensor.GetDpiAsync();
            trace.Enqueue(before);
            DpiTrace.Text = before > 0 ? $"{owner}   ·   {before} DPI" : "DPI unavailable";
            device.Notification += msg =>
            {
                foreach (var change in decoder.Decode(msg).Where(c => c.Number >= 4))
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (listening != cts || cts.IsCancellationRequested) return;
                        Highlight(change.Number - 1, change.Down);
                        if (change.Number == 9 && change.Down) sample = true;
                        if (history.Count == 12) history.Dequeue();
                        var id = $"G502 bit {change.Number - 1}";
                        history.Enqueue($"{MouseButtons.Label(id)} (bit {change.Number - 1}) {(change.Down ? "↓" : "↑")}");
                        Signal.Text = string.Join("   ·   ", history);
                    });
            };
            while (!cts.IsCancellationRequested)
            {
                await Task.Delay(400, cts.Token);
                if (sensor == null) continue;
                int after = await sensor.GetDpiAsync();
                if (after != before || sample)
                {
                    if (trace.Count >= 8) trace.Dequeue();
                    trace.Enqueue(after);
                    DpiTrace.Text = $"{owner}   ·   {string.Join(" → ", trace)} DPI";
                    before = after;
                    sample = false;
                }
            }
        }
        catch (OperationCanceledException) { if (history.Count == 0) Signal.Text = "No HID button reports. Check the DPI readings above."; }
        catch (Exception ex) { Signal.Text = ex.Message; }
        finally
        {
            listening = null;
            Listen.Content = "Start test  ·  20 s";
            if (history.Count == 0) LastButton.Text = "Test ended";
            Arm.IsEnabled = enabled && !busy;
        }
    }

}
