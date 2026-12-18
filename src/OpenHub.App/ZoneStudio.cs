using OpenHub.Core.Features;
using System.Globalization;
using OpenHub.Core.Profiles;
using System.Windows;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using TextBox=System.Windows.Controls.TextBox;
using M=System.Windows.Media;

namespace OpenHub.App;

public partial class MainWindow
{
    Zone[] zoneDraft=[];
    readonly Dictionary<string,int> zoneIndex=[];
    readonly Dictionary<string,List<Zone[]>> zoneUndo=[],zoneRedo=[];
    bool drawingZones;
    readonly Dictionary<string,Button> zoneSwatches=[];

    static M.SolidColorBrush Swatch(string hex)
    {
        var c=Rgb.Parse(hex);
        return new M.SolidColorBrush(M.Color.FromRgb(c.R,c.G,c.B));
    }
    void InitZones()
    {
        foreach(var mode in new[]{"Fixed","Breathing","Cycle","Off","Unchanged"}){
            var b=CommandButton(mode=="Unchanged"?"Ignore":mode,()=>ModifyZone(z=>z with{Mode=mode}));
            b.Padding=new Thickness(1,9,1,9); b.Margin=new Thickness(0,0,3,0);
            b.FontSize=13;b.Tag=mode;
            b.ToolTip=mode=="Unchanged"?"Leave this zone under device control":mode;
            Effects.Children.Add(b);
        }
        LightPanel.IsVisibleChanged+=(_,_)=>RefreshStage();
        StateChanged+=(_,_)=>RefreshStage();
        Workspace.SizeChanged+=(_,_)=>FitStage();
        foreach(var colour in swatches.Keys)
        {
            var hex=colour;
            var button=new Button{Background=M.Brushes.Transparent,Width=32,Height=36,Padding=new Thickness(2),
                ToolTip=hex=="#000000"?"Lights off":hex,Content=new System.Windows.Shapes.Ellipse
                {Width=25,Height=25,Fill=Swatch(hex),Stroke=M.Brushes.DimGray}};
            System.Windows.Automation.AutomationProperties.SetName(button,hex);
            button.Click+=(_,_)=>ColourZone(hex);
            zoneSwatches.Add(hex,button); ZoneColours.Children.Add(button);
        }
        ZoneCustom.Click+=(_,_)=>{
            var colour=Rgb.Parse(SelectedZones().First().Color);
            using var picker=new System.Windows.Forms.ColorDialog { FullOpen=true,
                Color=System.Drawing.Color.FromArgb(colour.R,colour.G,colour.B) };
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)
                ColourZone(new Rgb(picker.Color.R,picker.Color.G,picker.Color.B).ToString());
        };
        PreviewKeyDown+=(_,e)=>{
            if(!ZoneControls.IsVisible || !ZoneControls.IsEnabled || e.OriginalSource is TextBox ||
                System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Control)return;
            if(e.Key==System.Windows.Input.Key.Z)ZoneHistory(ZoneUndo,e);
            else if(e.Key==System.Windows.Input.Key.Y)ZoneHistory(ZoneRedo,e);
            else return;
            e.Handled=true;
        };
        ZoneHex.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){ZoneHexClick(ZoneHex,e);e.Handled=true;}};
        void ApplyPeriod()
        {
            if(drawingZones || !ZonePeriod.IsVisible)return;
            if(double.TryParse(ZonePeriod.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var seconds)
                && seconds is >=0.1 and <=65.535)
                ModifyZone(z=>z with{Period=(int)Math.Round(seconds*1000)});
            else DrawZones();
        }
        ZoneStrength.ValueChanged+=(_,e)=>{
            if(!drawingZones && ZoneTiming.IsVisible)
                ModifyZone(z=>z with{Brightness=(int)e.NewValue},ZoneStrength.IsMouseCaptureWithin);
        };
        ZoneStrength.LostMouseCapture+=(_,_)=>zoneSliding=false;
        ZonePeriod.LostKeyboardFocus+=(_,_)=>ApplyPeriod();
        ZonePeriod.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){ApplyPeriod();e.Handled=true;}};
    }

    void ZoneHexClick(object sender,RoutedEventArgs e)
    {
        try{ ColourZone(Rgb.Parse(ZoneHex.Text.Trim()).ToString()); }
        catch(FormatException){ZoneHex.ToolTip="Enter six hex digits";ZoneHex.SelectAll();ZoneHex.Focus();ZoneHex.BorderBrush=M.Brushes.Salmon;}
    }
    void ColourZone(string hex)=>ModifyZone(z=>z with{ Color=hex, Mode=SelectedZones().All(s=>s.Mode=="Breathing")?"Breathing":"Fixed" });
    Zone[] CurrentZones()=>zoneDraft.Where(z=>z.Device==currentDevice).OrderBy(z=>z.Index).ToArray();
    int ZoneIndex => zoneIndex.GetValueOrDefault(currentDevice,-1);
    Zone[] SelectedZones()=>CurrentZones().Where(z=>ZoneIndex<0 || z.Index==ZoneIndex).ToArray();
    void ReplaceZones(Zone[] zones)
    {
        zoneDraft=zoneDraft.Where(z=>z.Device!=currentDevice).Concat(zones).ToArray();
    }
    bool zoneSliding;
    void ModifyZone(Func<Zone,Zone> change,bool drag=false)
    {
        if(scene!=null || drawingZones || !LightPanel.IsVisible)return;
        var before=CurrentZones();
        var after=before.Select(z=>ZoneIndex<0 || ZoneIndex==z.Index ? change(z) : z).ToArray();
        if(before.SequenceEqual(after))return;
        if(!drag || !zoneSliding)RememberZones(before);
        zoneSliding=drag;
        ReplaceZones(after);
        DrawZones();
        ChangedByUser();
    }

    void RememberZones(Zone[] before)
    {
        if(!zoneUndo.TryGetValue(currentDevice,out var stack))zoneUndo[currentDevice]=stack=[];
        stack.Add(before); if(stack.Count>80)stack.RemoveAt(0);
        zoneRedo[currentDevice]=[];
    }

    void ZoneHistory(object sender,RoutedEventArgs e)
    {
        var (from,to)=sender==ZoneUndo ? (zoneUndo,zoneRedo) : (zoneRedo,zoneUndo);
        if(!from.TryGetValue(currentDevice,out var stack)||stack.Count==0)return;
        if(!to.TryGetValue(currentDevice,out var reverse))to[currentDevice]=reverse=[];
        reverse.Add(CurrentZones());
        ReplaceZones(stack[^1]); stack.RemoveAt(stack.Count-1);
        DrawZones();ChangedByUser();
    }

    string ZoneName(int index)=>currentDevice switch
    {
        "G502"=>index==0?"DPI lights":"Logo",
        "G733"=>index==0?"Top":"Bottom",
        _=>"Zone "+(index+1)
    };

    void DrawZones()
    {
        if(LightPanel.Visibility!=Visibility.Visible)return;
        drawingZones=true;
        try
        {
            FitStage();
            var all=CurrentZones();
            ZoneButtons.Children.Clear();
            if(all.Length==0){ ZoneControls.Visibility=Visibility.Collapsed; RefreshStage(); return; }
            ZoneControls.Visibility=Visibility.Visible;
            if(SelectedZones().Length==0)zoneIndex[currentDevice]=-1;
            var selected=SelectedZones();
            void Chip(int index,string name,string? colour)
            {
                var content=new StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal};
                if(colour!=null)content.Children.Add(new System.Windows.Shapes.Ellipse{
                    Fill=Swatch(colour),Width=12,Height=12,Stroke=M.Brushes.Gray,Margin=new Thickness(0,0,6,0)});
                content.Children.Add(new TextBlock{Text=name});
                var selectedNow=ZoneIndex==index;
                var chip=new Button{Content=content,Margin=new Thickness(0,0,5,4),Padding=new Thickness(6,7,6,7),FontSize=13,
                    Background=(M.Brush)Resources[selectedNow?"Accent":"Inactive"],
                    Foreground=selectedNow?M.Brushes.Black:M.Brushes.White};
                System.Windows.Automation.AutomationProperties.SetName(chip,name);
                chip.Click+=(_,_)=>{zoneIndex[currentDevice]=index;DrawZones();};
                ZoneButtons.Children.Add(chip);
            }
            Chip(-1,"All zones",null);
            foreach(var zone in all)
                Chip(zone.Index,ZoneName(zone.Index),zone.Mode switch {"Off"=>"#000000","Fixed" or "Breathing"=>zone.Color,_=>null});
            var first=selected.First();
            bool uniform=selected.All(z=>z.Mode==first.Mode);
            ZoneHeading.Text=ZoneIndex<0?"All zones":ZoneName(ZoneIndex);
            foreach(Button b in Effects.Children){
                bool active=uniform && (string)b.Tag==first.Mode;
                b.Background=(M.Brush)Resources[active?"Accent":"Inactive"];
                b.Foreground=active?M.Brushes.Black:M.Brushes.White;
            }
            RefreshStage();
            MixedEffect.Visibility=ShowIf(!uniform);
            ZoneTiming.Visibility=ShowIf(uniform && first.Mode is "Cycle" or "Breathing");
            ZonePeriod.Text=selected.All(z=>z.Period==first.Period)?(first.Period/1000d).ToString("0.###",CultureInfo.CurrentCulture):"";
            ZoneStrength.Value=first.Brightness;
            ZonePower.Text=selected.All(z=>z.Brightness==first.Brightness)?first.Brightness+"%":"Mixed";
            var activeHex=uniform && selected.All(z=>z.Color==first.Color) && first.Mode is "Fixed" or "Breathing" ? first.Color:null;
            ZoneHex.Text=activeHex??"";
            ZoneHex.ClearValue(TextBox.BorderBrushProperty);
            foreach(var (hex,button) in zoneSwatches)
            {
                var dot=(System.Windows.Shapes.Ellipse)button.Content;
                dot.Stroke=hex==activeHex?M.Brushes.White:M.Brushes.DimGray;
                dot.StrokeThickness=hex==activeHex?3:1;
            }
            ZoneHint.Text=(!uniform || first.Mode is "Cycle" or "Unchanged" or "Off") ?
                "Choosing a colour switches the selected zones to Fixed." :
                ZoneIndex<0?"Changes apply to every zone.":"Only "+ZoneName(ZoneIndex)+" will change.";
            if(currentDevice=="G502" && ZoneIndex==0 && first.Mode is not ("Off" or "Unchanged"))
                ZoneHint.Text="All three bars stay lit at every DPI level. The logo is controlled separately.";
            ZoneUndo.IsEnabled=zoneUndo.GetValueOrDefault(currentDevice)?.Count>0;
            ZoneRedo.IsEnabled=zoneRedo.GetValueOrDefault(currentDevice)?.Count>0;
        }
        finally {drawingZones=false;}
    }
}
