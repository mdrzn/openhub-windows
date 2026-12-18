using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using OpenHub.Core;
using OpenHub.Core.Features;
using OpenHub.Core.Profiles;
using OpenHub.Hid;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using MessageBox = System.Windows.MessageBox;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;

namespace OpenHub.App;

public partial class MainWindow : Window
{
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenHub");
    static readonly string Config = Path.Combine(Folder, "profiles.json");
    readonly Controller hardware = new();
    readonly GHubDetector ghub = GHubDetector.ForThisMachine();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };

    readonly Foreground foreground;
    static Catalog Defaults()
    {
        var devices = OpenHub.Core.DeviceCatalog.All.ToDictionary(d=>d.Model,d=>d.Zones);
        var zones = devices.SelectMany(pair => Enumerable.Range(0, pair.Value).Select(i => new Zone(pair.Key, i, "Unchanged"))).ToArray();
        return new Catalog([new Profile("Desktop", "", 0, 0, zones, [])]);
    }
    Catalog saved = Defaults();
    Profile[] draft = [];
    int editing = -1, ticks;
    bool enabled, busy, pending, quitting, releasing;
    string active = "";
    Profile? applied;
    HashSet<string> unavailable = [];
    CancellationTokenSource? run;

    readonly bool inspect;
    bool resumeLive, resumeKeys, sessionLocked, disconnected, suspended, armAfterApply;
    public MainWindow(bool inspect = false, bool live = false, bool keys = false)
    {
        InitializeComponent();
        InitPicker();
        MinWidth=Math.Min(MinWidth,SystemParameters.WorkArea.Width);
        MinHeight=Math.Min(MinHeight,SystemParameters.WorkArea.Height);
        Studio.SizeChanged+=(_,_)=>MonitorPane.Width=Math.Max(0,Studio.ActualWidth*.5-10);
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)stopVideo?.Invoke();};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)stopVideo?.Invoke();};
        Closed+=(_,_)=>stopVideo?.Invoke();
        this.inspect = inspect;
        InitKeyboardPreview();
        InitBoard(); InitZones(); InitLighting();
        if (inspect)
        {
            FirmwareButton.IsEnabled = false;
            Title = "OpenHub 0.16.1   /   Read-only test";
            SaveProfiles.IsEnabled = Camera.IsEnabled = Headset.IsEnabled = Mic.IsEnabled = false;
            SaveProfiles.Content = "Read only";
        }
        DrawMap();
        CreateNavigation();
        Hz.ItemsSource = new[] { 0, 125, 250, 500, 1000 };
        foreground = new Foreground(() => { shortcuts?.Cancel(); debounce.Stop(); debounce.Start(); });
        debounce.Tick += (_, _) => { debounce.Stop(); UpdateMode(); };
        timer.Tick += (_, _) => { UpdateMode(); if (++ticks % 12 == 0) Refresh(true); };
        if (!inspect) StartCatalog();
        Closing += (_, e) => { if (inspect) { listening?.Cancel(); return; } if (!quitting) { e.Cancel = true; Hide(); } };
        try
        {
            if (File.Exists(Config))
            {
                saved = Catalog.Load(Config);
                resumeLive = live && !inspect;
                resumeKeys = resumeLive && keys;
            }
            else saved = ImportSelected();
            Status.Text = File.Exists(Config) ? "Local profiles loaded." : "Preview from G HUB. Save to keep a local copy.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        LoadDraft(saved);
        InitGallery();
        SystemEventsStart();
        timer.Start();
        UpdateMode();
        if (!enabled) Refresh(false);
    }

    void LoadDraft(Catalog catalog)
    {
        editedLights.Clear();
        editing = -1;
        draft = catalog.Profiles.ToArray();
        Profiles.ItemsSource = draft;
        Profiles.SelectedIndex = 0;
        Auto.IsChecked = catalog.AutoSwitch;
    }

    void ReadEditor()
    {
        if (editing < 0) return;
        if (!int.TryParse(Dpi.Text, out int dpi) || (dpi != 0 && (dpi < 100 || dpi > 25600 || dpi % 50 != 0)))
            throw new InvalidDataException("G502 DPI must be 100–25600 in steps of 50, or 0 to skip.");
        var rules = bindings.Select(f => f()).ToArray();
        OpenHub.Core.Input.Binding.Validate(rules);
        draft[editing] = draft[editing] with
        {
            Exe = editing == 0 ? "" : Exe.Text.Trim(),
            Dpi = dpi,
            Hz = (int)Hz.SelectedItem,
            Zones = zoneDraft.Append(look.Zone).ToArray(),
            Keyboard = custom,
            Bindings = rules
        };
    }

    void Selected(object sender, SelectionChangedEventArgs args)
    {
        var index = Profiles.SelectedIndex;
        if (index < 0 || editing == index) return;
        try { ReadEditor(); }
        catch (Exception ex) { Status.Text = ex.Message; Profiles.SelectedIndex = editing; return; }
        editing = index;
        var p = draft[index];
        listening?.Cancel();
        Exe.Visibility = index == 0 ? Visibility.Collapsed : Visibility.Visible;
        Remove.Visibility = index > 0 ? Visibility.Visible : Visibility.Collapsed;
        Warnings.Text = string.Join(" ", p.Warnings);
        Warnings.Visibility = p.Warnings.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Exe.Text = index == 0 ? "Default for other apps" : p.Exe; Exe.IsEnabled = index != 0;
        Dpi.Text = p.Dpi.ToString(); Hz.SelectedItem = p.Hz;
        zoneDraft=p.Zones.Where(z=>z.Device!="G512").ToArray();
        zoneUndo.Clear(); zoneRedo.Clear();
        FillTools(p);
        FilterLighting();
        UpdateGallery();
        DrawZones();
        previewSuspended=false;
        LightingChanged();
    }

    void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (editing <= 0 || MessageBox.Show(this, "Remove this local profile? G HUB is unaffected.", "Remove profile", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
        editedLights.RemoveWhere(item=>item.Exe==draft[editing].Exe);
        draft = draft.Where((_, i) => i != editing).ToArray();
        editing = -1;
        Profiles.ItemsSource = draft;
        Profiles.SelectedIndex = 0;
        Status.Text = "Profile removed from preview. Save to keep this change.";
    }

    void AddProfile(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Applications|*.exe", Title = "Copy this profile to an application" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            ReadEditor();
            var exe = Path.GetFileName(dialog.FileName);
            if (draft.Any(p => p.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("This application already has a profile.");
            draft = [.. draft, draft[editing] with { Name = Path.GetFileNameWithoutExtension(exe), Exe = exe, Warnings = [], Suggestions = [], Bindings = [] }];
            editing = -1;
            Profiles.ItemsSource = draft;
            Profiles.SelectedIndex = draft.Length - 1;
            Status.Text = "New profile copied. Save to keep it.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    void ImportClick(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Replace this preview with G HUB profiles? Unsaved edits will be lost.", "Import", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
        try { LoadDraft(sender == ImportAll ? GHubDatabase.Read() : ImportSelected()); Status.Text = "Imported for review. Save to replace local profiles."; }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            ReadEditor();
            var next = new Catalog(draft.ToArray(), Auto.IsChecked == true);
            if (inspect) return;
            next.Save(Config);
            saved = next; editedLights.Clear(); previewSuspended=false; LightingChanged();
            UpdateKeyboard();
            Status.Text = "Profiles saved.";
            UpdateMode();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    void RefreshClick(object sender, RoutedEventArgs e) => Refresh(false);

    async void UpdateMode()
    {
        if (quitting || releasing || updatingFirmware) return;
        bool locked = ghub.IsRunning;
        if (locked) resumeLive = resumeKeys = armAfterApply = false;
        if (resumeLive && !busy && !sessionLocked && !disconnected && !suspended && !hardware.Owned && listening == null)
        {
            enabled = true;
            armAfterApply = resumeKeys;
            resumeLive = resumeKeys = false;
            RestoreCameraPreset();
        }
        if (locked && enabled) { Stop(); return; }
        var p = saved.Select(OpenHub.App.Foreground.Current());
        if (active != p.Name) { active = p.Name; PublishStatus(); }
        Mode.Text = (inspect ? "Read-only test" : locked ? "G HUB active · Preview" : enabled ? "Live" : "Preview") + "   /   " + active;
        Control.IsEnabled = !inspect && !locked && !busy && File.Exists(Config);
        Control.Content = enabled ? "Release devices" : !busy && hardware.Owned ? "Retry release" : "Enable control";
        Arm.IsEnabled = armed || enabled && !busy && listening == null;
        if (enabled && applied != p) Refresh(false);
        if (armed)
        {
            try { await SyncBindings(p); }
            catch (Exception ex) { await Disarm(); Status.Text = ex.Message; }
        }
        ShowLightingStatus();
        RefreshAudioTools();
        UpdateGallery();
        UpdateShortcutState();
        studioRefresh?.Invoke();
        if (enabled && applied==p && !lightWriting && !busy && scene==null && lightError==null &&
            !lightTimer.IsEnabled && NextWrite()!=null) lightTimer.Start();
        if (hardware.AnimationError != null) Status.Text = hardware.AnimationError;
    }

    async void ControlClick(object sender, RoutedEventArgs e)
    {
        if (enabled || hardware.Owned) { await Release(); return; }
        if (ghub.IsRunning || busy || updatingFirmware) return;
        if (inspect) return;
        enabled = true;
        UpdateMode();
    }

    async void Stop() => await Release();

    async Task Release()
    {
        if (releasing) return;
        armAfterApply = false;
        releasing = true;
        lightTimer.Stop(); lightCancel?.Cancel(); sentLights.Clear(); uncertain.Clear();
        bassRun?.Cancel(); BassState = "Idle";
        scene = null;
        SyncButton.Content = "Sync lighting";
        Control.IsEnabled = false;
        enabled = false;
        applied = null;
        UpdateKeyboard();
        run?.Cancel();
        await Disarm();
        try
        {
            var rows = await Task.Run(() => hardware.Run(restore: true));
            Status.Text = hardware.Owned ? "Some devices are unavailable. Reconnect and retry." : "Released to firmware. Mouse settings restored.";
            ShowReadings(rows);
            PublishStatus();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        releasing = false;
        UpdateMode();
    }

    async void Refresh(bool periodic)
    {
        if (quitting || releasing || updatingFirmware) return;
        if (busy || lightWriting) { if(!periodic) pending = true; return; }
        busy = true;
        Control.IsEnabled = false;
        var p = enabled ? saved.Select(OpenHub.App.Foreground.Current()) : null;
        using var cts = new CancellationTokenSource();
        run = cts;
        try
        {
            var write = periodic && applied == p ? null : p;
            var currentScene = write == null ? null : scene;
            var rows = await Task.Run(() => hardware.Run(write, token: cts.Token, scene: currentScene, samples: currentScene == null ? null : () => new SceneSource(currentScene.Mode)));
            if (cts.IsCancellationRequested) return;
            UpdateInventory(hardware.DetectedProducts, await Task.Run(CameraSettings.Present));
            ShowReadings(rows);
            if (write != null)
            {
                sentLights.Clear(); uncertain.Clear();
                applied = write;
                UpdateKeyboard();
                Status.Text = rows.All(r => r.State is "Applied" or "Disconnected") ? $"Applied {write.Name}." : "Some devices were skipped. Refresh to retry.";
            }
            if (enabled && (periodic || write != null)) ApplyBass();
            if (periodic && enabled && rows.Any(r => r.State == "Connected" && unavailable.Contains(r.Model))) pending = true;
            unavailable = rows.Where(r => r.State is not ("Connected" or "Applied")).Select(r => r.Model).ToHashSet();
            if (currentScene != null) Status.Text = $"Lighting sync · {currentScene.Mode} · {rows.Count(r => r.State == "Applied")} devices";
            PublishStatus();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally
        {
            run = null;
            busy = false;
            if(!releasing && !quitting)LightingChanged();
            Arm.IsEnabled = armed || enabled && !releasing && listening == null;
            Control.IsEnabled = !inspect && !releasing && !ghub.IsRunning && File.Exists(Config);
            if (armAfterApply && enabled && !releasing && !quitting && applied != null && !ghub.IsRunning &&
                readings.Any(r => r.Model == "G502" && r.State == "Applied"))
            {
                armAfterApply = false;
                if (!armed) ArmClick(Arm, new RoutedEventArgs());
            }
            if (pending && !quitting) { pending = false; Refresh(false); }
        }
    }

    Reading[] readings = [];
    void PublishStatus()
    {
        if (inspect) return;
        try
        {
            Directory.CreateDirectory(Folder);
            var file = Path.Combine(Folder, "status.json");
            var snapshot = new { active, enabled, armed, bassMode = BassMode, bass = BassState, sync = scene?.Mode.ToString(), devices = readings, updated = DateTime.UtcNow };
            File.WriteAllText(file + ".tmp", System.Text.Json.JsonSerializer.Serialize(snapshot));
            File.Move(file + ".tmp", file, true);
        }
        catch (Exception ex) { Status.Text = "Status file: " + ex.Message; }
    }

    public bool CanRelease => enabled || hardware.Owned;
    public bool Armed => armed;
    public string Summary => (enabled ? "Live" : "Preview") + " · " + active + (armed ? " · Shortcuts on" : "");
    public Task ReleaseAll() => Release();
    public Task StopShortcuts() => Disarm();

    void ShowReadings(Reading[] rows)
    {
        readings = rows;

        foreach (var r in rows)
        {
            string detail = r.Battery != null ? $"{r.Battery}% battery" : r.Dpi != null ? $"{r.Dpi} DPI · {r.Hz} Hz" : r.State;
            if (r.Model == "G502") MouseLive.Text = detail;
            if (details.TryGetValue(r.Model, out var item))
            {
                item.Text = detail.StartsWith("Headset asleep") ? "Asleep" : detail;
                item.ToolTip = detail;
                if (currentDevice == r.Model) ProductState.Text = LightStatus.Text = item.Text;
            }
        }
        UpdateGallery();
    }

    void SystemEventsStart()
    {
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSession;
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPower;
    }
    void SystemEventsStop()
    {
        Microsoft.Win32.SystemEvents.SessionSwitch -= OnSession;
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPower;
    }
    void OnSession(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            switch (e.Reason)
            {
                case Microsoft.Win32.SessionSwitchReason.SessionLock: sessionLocked = true; break;
                case Microsoft.Win32.SessionSwitchReason.SessionUnlock: sessionLocked = false; break;
                case Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect: disconnected = true; break;
                case Microsoft.Win32.SessionSwitchReason.ConsoleConnect: disconnected = false; break;
                default: return;
            }
            CheckSession();
        });
    }
    void OnPower(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode is Microsoft.Win32.PowerModes.Suspend or Microsoft.Win32.PowerModes.Resume)
            Dispatcher.BeginInvoke(() => { suspended = e.Mode == Microsoft.Win32.PowerModes.Suspend; CheckSession(); });
    }
    void CheckSession()
    {
        if (quitting || inspect) return;
        if (!sessionLocked && !suspended && !disconnected) { UpdateMode(); return; }
        if (!enabled) return;
        resumeLive = true;
        resumeKeys = armed || armAfterApply;
        Stop();
    }

    public async Task Quit()
    {
        if (quitting || releasing || updatingFirmware) return;
        quitting = true;
        catalogTimer.Stop(); catalogCancel.Cancel(); firmwareWindow?.Close();
        listening?.Cancel();
        SystemEventsStop();
        timer.Stop(); debounce.Stop(); foreground.Dispose();
        run?.Cancel();
        if (enabled || hardware.Owned) await Release();
        else await Disarm();
        System.Windows.Application.Current.Shutdown();
    }
}
