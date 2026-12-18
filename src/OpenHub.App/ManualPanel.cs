using OpenHub.Core.Profiles;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Brushes = System.Windows.Media.Brushes;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace OpenHub.App;

public partial class MainWindow
{
    void RestoreCameraPreset()
    {
        var path = Path.Combine(Folder, "C920.json");
        if (!File.Exists(path) || !File.Exists(Path.Combine(Folder, "C920.autoload"))) return;
        try
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, DeviceValue>>(File.ReadAllText(path)) ?? throw new InvalidDataException();
            if (values.GetValueOrDefault("Exposure")?.Automatic == true) values.Remove("Gain");
            using var camera = new CameraSettings();
            new Adjustment(camera).Set(values);
        }
        catch (Exception ex) { ProductState.ToolTip = "C920 preset skipped · " + ex.Message; }
    }

    // Keep the undo history while releasing the Windows device between actions.
    sealed class ManualSession(bool camera): IDeviceSettings
    {
        public CameraPreview? Video;
        IDeviceSettings? current;
        public void Run(Action action)
        {
            if(Video!=null){
                current=Video.Camera;
                try{action();}finally{current=null;}
                return;
            }
            using IDeviceSettings device=camera?new CameraSettings():new MicrophoneSettings();
            current=device;
            try{action();}finally{current=null;}
        }
        public IReadOnlyList<SettingRange> Read()=>current!.Read();
        public void Apply(string name,DeviceValue value)=>current!.Apply(name,value);
        public void Dispose()=>current?.Dispose();
    }

    void ManualClick(object sender,RoutedEventArgs e)
    {
        bool camera=sender==Camera;
        StartStudio(camera?"Camera controls":"Microphone");
        var device=new ManualSession(camera);
        try{device.Run(()=>ShowSettings(camera,device));}
        catch(Exception ex)
        {
            var card=Card(StudioBody,"Device unavailable");
            card.Children.Add(CopyText(ex.Message));
            StudioTabs.Children.Add(CommandButton("Retry",()=>ManualClick(sender,e)));
        }
    }

    void ShowSettings(bool camera,ManualSession device)
    {
        var ranges=device.Read();
        if(ranges.Count==0)throw new InvalidOperationException("No supported settings. Close other camera applications and retry.");
        var changes=new Adjustment(device);
        string name=camera?"C920":"G733";
        Banner(name,camera?"C920 HD Pro":"G733",camera?"Adjust the camera driver. Other apps can override these settings.":"Change the Windows input level independently of headset playback.","#233E49");
        var grid=Columns();
        var lens=Card(grid,camera?"Lens & framing":"Input level");
        var picture=camera?Card(grid,"Image",1):lens;
        var readers = new Dictionary<string, Func<DeviceValue>>();
        var setters = new Dictionary<string, Action<DeviceValue>>();
        bool updating=false;
        Action? cancelPending=null;
        var switches=new Dictionary<string,CheckBox>();
        var sliders=new Dictionary<string,Slider>();
        foreach (var r in ranges)
        {
            var row = new DockPanel { Height = 43 };
            var root=r.Name is "Brightness" or "Contrast" or "Saturation" or "Sharpness" or "White balance" or "Gain" or "Hue" ? picture:lens;
            var label = new TextBlock { Text = r.Name, Width = 104, VerticalAlignment = VerticalAlignment.Center };
            var value = new TextBlock { Width = 55, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
            var automatic = new CheckBox { Content = "Auto", Width = 73, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Visibility = r.CanAuto ? Visibility.Visible : Visibility.Hidden };
            var slider = new Slider
            {
                Minimum = r.Min,
                Maximum = r.Max,
                TickFrequency = r.Step,
                IsSnapToTickEnabled = true,
                SmallChange = r.Step,
                LargeChange = 5.0 * r.Step,
                VerticalAlignment = VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetName(slider,r.Name);
            slider.ValueChanged += (_, _) => value.Text = ((int)slider.Value).ToString();
            sliders[r.Name]=slider;
            switches[r.Name]=automatic;
            if(r.Name=="Exposure")
            {
                automatic.Checked+=(_,_)=>{if(sliders.TryGetValue("Gain",out var gain))gain.IsEnabled=false;};
                automatic.Unchecked+=(_,_)=>{if(sliders.TryGetValue("Gain",out var gain))gain.IsEnabled=true;};
            }
            automatic.Checked += (_, _) => slider.IsEnabled = false;
            automatic.Unchecked += (_, _) => slider.IsEnabled = true;
            readers.Add(r.Name, () => new((int)slider.Value, automatic.IsChecked == true));
            setters.Add(r.Name, v => { slider.Value = v.Number; value.Text = v.Number.ToString(); automatic.IsChecked = v.Automatic; });
            setters[r.Name](r.Current);
            DockPanel.SetDock(automatic, Dock.Right); DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(label); row.Children.Add(automatic); row.Children.Add(value); row.Children.Add(slider);
            root.Children.Add(row);
        }
        if(sliders.TryGetValue("Gain",out var gain) && readers.TryGetValue("Exposure",out var exp))gain.IsEnabled=!exp().Automatic;
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var note = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
        StudioFooter.Children.Add(buttons); StudioFooter.Children.Add(note);
        void ActionButton(string text, Action click)
        {
            var b=CommandButton(text,()=>{},text=="Apply");
            b.IsEnabled=!inspect || text=="Load preset";
            b.Click += (_, _) => { try { cancelPending?.Invoke(); updating=true; if(text is "Apply" or "Undo session")device.Run(click);else click(); } catch (Exception ex) { note.Text = ex.Message; } finally{updating=false;} };
            buttons.Children.Add(b);
        }
        Dictionary<string, DeviceValue> Values()
        {
            var data=readers.ToDictionary(p=>p.Key,p=>p.Value());
            if(data.GetValueOrDefault("Exposure")?.Automatic==true)data.Remove("Gain");
            return data;
        }
        void Update() { foreach (var r in device.Read()) setters[r.Name](r.Current); }
        var preset = Path.Combine(Folder, name + ".json");
        var autoPath = Path.Combine(Folder, "C920.autoload");
        var autoLoad = new CheckBox { Content = "Restore saved preset on live startup and resume", IsChecked = File.Exists(autoPath), Foreground = Brushes.White };
        autoLoad.Margin=new Thickness(0,12,0,0);
        if(camera)lens.Children.Add(autoLoad);
        if(setters.ContainsKey("Gain") && readers.ContainsKey("Exposure"))
            note.Text="Switch exposure to manual to adjust gain.";
        ActionButton("Apply", () => { changes.Set(Values()); Update(); note.Text = "Applied. Values read back from Windows."; });
        ActionButton("Undo session", () => { changes.Restore(); Update(); note.Text = "Initial values restored."; });
        ActionButton("Save preset", () =>
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(preset + ".tmp", JsonSerializer.Serialize(Values()));
            File.Move(preset + ".tmp", preset, true);
            if (camera)
            {
                if (autoLoad.IsChecked == true) File.WriteAllText(autoPath, "");
                else File.Delete(autoPath);
            }
            note.Text = "Local preset saved.";
        });
        ActionButton("Load preset", () =>
        {
            var loaded = JsonSerializer.Deserialize<Dictionary<string, DeviceValue>>(File.ReadAllText(preset)) ?? throw new InvalidDataException();
            foreach (var r in ranges) if (loaded.TryGetValue(r.Name, out var v)) setters[r.Name](r.Checked(v));
            note.Text = "Preview loaded. Choose Apply to send changes.";
        });
        ActionButton("Defaults",()=>{
            foreach(var r in ranges)setters[r.Name](new DeviceValue(r.Default,r.CanAuto));
            note.Text="Default values loaded. Apply to confirm.";
        });
        if(!camera)return;
        var banner=StudioBody.Children[0];
        var left=grid.Children[0];
        var right=grid.Children[1];
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        var debounce=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(110)};
        var changed=new HashSet<string>();
        cancelPending=()=>{debounce.Stop();changed.Clear();};
        var preview=CommandButton("Preview",()=>{},true);
        var optics=CommandButton("Lens",()=>{});
        var image=CommandButton("Image",()=>{});
        optics.Click+=(_,_)=>Select(true);image.Click+=(_,_)=>Select(false);
        StudioTabs.Children.Add(optics);StudioTabs.Children.Add(image);StudioTabs.Children.Add(preview);
        void Select(bool lensPage)
        {
            left.Visibility=ShowIf(lensPage);
            right.Visibility=ShowIf(!lensPage);
            optics.IsEnabled=!lensPage;image.IsEnabled=lensPage;
            StudioScroll.ScrollToTop();
        }
        void Layout(bool live)
        {
            banner.Visibility=ShowIf(!live);
            MonitorPane.Visibility=optics.Visibility=image.Visibility=ShowIf(live);
            grid.ColumnDefinitions[1].Width=live?new GridLength(0):new GridLength(1,GridUnitType.Star);
            Grid.SetColumn(right,live?0:1);
            if(live)Select(true);
            else left.Visibility=right.Visibility=Visibility.Visible;
            preview.Content=live?"Stop preview":"Preview";
            StudioScroll.ScrollToTop();
        }
        Layout(false);
        void Stop()
        {
            timer.Stop();debounce.Stop();changed.Clear();
            VideoFrame.Source=null;
            var old=device.Video;
            device.Video=null;
            if(old==null)return;
            old.Dispose();
            Layout(false);
            note.Text="Preview stopped. Undo session restores earlier settings.";
        }
        stopVideo=Stop;
        long started=0;
        timer.Tick+=(_,_)=>{
            if(device.Video==null)return;
            try{
                var frame=device.Video.Frame();
                if(frame!=null){
                    if(VideoFrame.Source==null)note.Text=inspect?"Read only":"Live · Changes go to the camera. Undo session restores earlier settings.";
                    VideoFrame.Source=frame;
                }
                else if(Environment.TickCount64-started>6000)throw new TimeoutException("Camera did not deliver frames.");
            }catch(Exception ex){Stop();note.Text="Preview stopped. "+ex.Message;}
        };
        preview.Click+=(_,_)=>{
            if(device.Video!=null){Stop();return;}
            try{
                device.Video=new CameraPreview();
                device.Video.Start();
                Layout(true);
                started=Environment.TickCount64;
                note.Text="Starting C920…";
                timer.Start();
            }catch(Exception ex){Stop();note.Text="Cannot start preview. Check camera access and other apps. "+ex.Message;}
        };
        void Queue(string key)
        {
            if(device.Video==null||inspect||updating)return;
            changed.Add(key);
            debounce.Stop();debounce.Start();
        }
        foreach(var (key,slider) in sliders)slider.ValueChanged+=(_,_)=>Queue(key);
        foreach(var (key,box) in switches){
            box.Checked+=(_,_)=>Queue(key);
            box.Unchecked+=(_,_)=>Queue(key);
        }
        debounce.Tick+=(_,_)=>{
            debounce.Stop();
            if(device.Video==null||inspect)return;
            try{
                var dirty=Values().Where(x=>changed.Contains(x.Key)).ToDictionary();
                device.Run(()=>changes.Set(dirty));
                note.Text="Live · Changes go to the camera. Undo session restores earlier settings.";
            }catch(Exception ex){note.Text=ex.Message;}
            finally{changed.Clear();}
        };
    }
}
