using OpenHub.Core.Features;
using OpenHub.Core.Profiles;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using M=System.Windows.Media;
using Border=System.Windows.Controls.Border;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly Dictionary<byte,(Border Cap,TextBlock Text,Border Lamp)> caps=[];
    readonly Dictionary<byte,long> pressed=[];
    readonly DispatcherTimer keyTimer=new(){Interval=TimeSpan.FromMilliseconds(80)};
    bool showingKeys;
    readonly M.Brush selectedTint=new M.SolidColorBrush(M.Color.FromArgb(24,255,255,255));
    bool animateKeys;

    public void ShowKeyboard()
    {
        Show();
        Navigate(nav["G512"], new RoutedEventArgs());
        Activate();
    }

    void InitKeyboardPreview()
    {
        KeyView.IsVisibleChanged+=(_,_)=>UpdateKeyboard();
        Activated+=(_,_)=>UpdateKeyboard();
        Deactivated+=(_,_)=>ClearPresses();
        StateChanged+=(_,_)=>UpdateKeyboard();
        keyTimer.Tick+=(_,_)=>RenderKeys();
        Closed+=(_,_)=>{ keyTimer.Stop(); ComponentDispatcher.ThreadFilterMessage-=ObserveKey; };
    }

    void ClearPresses()
    {
        if(pressed.Count==0)return;
        pressed.Clear();
        if(showingKeys) RenderKeys();
    }

    // Only observe messages addressed to this window. Never consume a key or register a hotkey.
    void ObserveKey(ref MSG msg,ref bool handled)
    {
        if(!showingKeys || !IsActive || msg.message is not (0x100 or 0x101 or 0x104 or 0x105)
            || msg.hwnd!=new WindowInteropHelper(this).Handle) return;
        int data=(int)msg.lParam;
        byte usage=G512Layout.Usage((data>>16)&255,(data&0x1000000)!=0,(int)msg.wParam);
        if(usage==0)return;
        var down=msg.message is 0x100 or 0x104;
        if(down && pressed.GetValueOrDefault(usage)==long.MaxValue) return;
        pressed[usage]=down ? long.MaxValue : Environment.TickCount64+250;
        RenderKeys();
    }

    void UpdateKeyboard()
    {
        bool visible=currentDevice=="G512" && KeyView.IsVisible && WindowState!=WindowState.Minimized && !quitting;
        if(visible!=showingKeys)
        {
            showingKeys=visible;
            if(visible) ComponentDispatcher.ThreadFilterMessage+=ObserveKey;
            else { ComponentDispatcher.ThreadFilterMessage-=ObserveKey; pressed.Clear(); keyTimer.Stop(); }
        }
        if(!visible)return;
        KeyboardTools.IsEnabled=scene==null;
        BoardHint.Text=scene!=null ? "Stop lighting sync to edit the keyboard." : Editable ? "Click or drag to select · Ctrl+click to add or remove · Choose a colour" : "Choose Fixed or Wave to colour individual keys.";
        Board.Cursor=Editable && scene==null ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Arrow;
        Board.ToolTip=scene!=null ? "Stop lighting sync before editing" : "Click a key, drag to select a group or Ctrl+click to toggle. Right-click restores the base.";
        if(caps.Count==0)
        {
            KeyBody.Source=art.GetValueOrDefault("G512");
            foreach(var k in G512Layout.Caps)
            {
                var text=new TextBlock {Text=k.Legend,FontSize=k.Legend.Length>2?11:14,FontWeight=FontWeights.SemiBold,
                    HorizontalAlignment=System.Windows.HorizontalAlignment.Center,VerticalAlignment=System.Windows.VerticalAlignment.Center};
                var cap=new Border {Width=k.Width-2,Height=k.Height-2,CornerRadius=new CornerRadius(4),
                    BorderThickness=new Thickness(1.1),Child=text};
                Canvas.SetLeft(cap,k.X+1); Canvas.SetTop(cap,k.Y+9);
                var lamp=new Border {Width=k.Width-2,Height=k.Height-2,CornerRadius=new CornerRadius(4)};
                Canvas.SetLeft(lamp,k.X+1); Canvas.SetTop(lamp,k.Y+9); KeyLight.Children.Add(lamp);
                KeyCaps.Children.Add(cap);
                caps[k.Usage]=(cap,text,lamp);
            }
        }
        RenderKeys();
    }

    void RenderKeys()
    {
        if(!showingKeys)return;
        long time=Environment.TickCount64;
        var comparing=previewSuspended && IsActiveEdit && !syncingEditor && scene==null;
        var shown=comparing?FromProfile(applied!):look;
        var paint=shown.Paint;
        var z=shown.Zone;
        bool sync=scene!=null && enabled;
        bool live=enabled && applied!=null && editing>=0 && draft[editing].Name==applied.Name &&
            (shown.Same(FromProfile(applied)) || CanPreview && LightDraft("G512").Matches(sentLights.GetValueOrDefault("G512")));
        var fromHardware=hardware.KeyboardFrame;
        var painted=sync ? null : live && paint?.Wave==true && fromHardware!=null && !fromHardware.ContainsKey(0)
            ? fromHardware : paint?.Frame(time);
        Rgb uniform=default;
        string mode=z?.Mode ?? "Unchanged";
        if(sync) { mode="Sync · "+scene!.Mode; uniform=fromHardware?.GetValueOrDefault((byte)0) ?? default; }
        else if(paint!=null) mode=(paint.Wave?"Wave":"Per-key")+" · "+paint.Overrides.Count+" painted";
        else if(z!=null)
        {
            var color=Rgb.Parse(z.Color);
            double phase=(time%z.Period)/(double)z.Period;
            double scale=(1-Math.Cos(phase*Math.Tau))*z.Brightness/200.0;
            uniform=z.Mode switch {
                "Fixed"=>color, "Cycle"=>KeyPaint.Spectrum(phase,z.Brightness),
                "Breathing"=>new((byte)(color.R*scale),(byte)(color.G*scale),(byte)(color.B*scale)), _=>default };
            if(z.Mode is "Fixed" or "Breathing")mode+="  "+z.Color;
        }
        animateKeys=sync || paint?.Wave==true || (paint==null && z?.Mode is "Cycle" or "Breathing");
        var profile=editing>=0 ? draft[editing].Name : "";
        var title=(sync ? active : profile)+"   ·   "+mode+(comparing ? "   ·   Saved colours" : Different ? "   ·   Unsaved" : live ? "" : "   ·   Preview");
        if(ProductTitle.Text!="G512   ·   "+title) ProductTitle.Text="G512   ·   "+title;
        var brushes=new Dictionary<Rgb,(M.Brush Light,M.Brush Rim,M.Brush Fill)>();
        foreach(var (id,(cap,text,lamp)) in caps)
        {
            var c=painted?.GetValueOrDefault(id) ?? uniform;
            if(!brushes.TryGetValue(c,out var b))
            {
                M.Brush Ink(byte a)=>new M.SolidColorBrush(M.Color.FromArgb(a,c.R,c.G,c.B));
                b=c.IsBlack ? (M.Brushes.SlateGray,M.Brushes.Transparent,M.Brushes.Transparent) : (Ink(255),Ink(60),Ink(17));
                brushes[c]=b;
            }
            if(pressed.TryGetValue(id,out var until) && until<=time) pressed.Remove(id);
            bool highlight=pressed.ContainsKey(id);
            bool selected=!sync && !comparing && !Whole && selection.Contains(id);
            cap.BorderBrush=highlight || selected?M.Brushes.White:b.Rim;
            cap.BorderThickness=new Thickness(selected?2:1.1);
            lamp.Background=highlight?M.Brushes.White:c.IsBlack?M.Brushes.Black:b.Light;
            cap.Background=highlight?M.Brushes.White:selected?selectedTint:b.Fill;
            text.Visibility=KeyBody.Source==null ? Visibility.Visible : Visibility.Hidden;
            if(highlight && KeyBody.Source!=null) cap.Background=new M.SolidColorBrush(M.Color.FromArgb(110,255,255,255));
            text.Foreground=highlight?M.Brushes.Black:b.Light;
        }
        if(animateKeys || pressed.Values.Any(v=>v!=long.MaxValue)) { if(!keyTimer.IsEnabled) keyTimer.Start(); } else keyTimer.Stop();
    }
}
