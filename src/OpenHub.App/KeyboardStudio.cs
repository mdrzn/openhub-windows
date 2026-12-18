using OpenHub.Core.Features;
using OpenHub.Core.Profiles;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using M=System.Windows.Media;
using Button=System.Windows.Controls.Button;
using TextBox=System.Windows.Controls.TextBox;
using Point=System.Windows.Point;
using KeyEventArgs=System.Windows.Input.KeyEventArgs;
using MouseEventArgs=System.Windows.Input.MouseEventArgs;

namespace OpenHub.App;

public partial class MainWindow
{
    KeyboardLook look=new(new Zone("G512",0,"Unchanged"),null);
    HashSet<byte> selection=new(KeyboardGroups.All);
    HashSet<byte> beforeDrag=[];
    Point? anchor;
    bool toggle, syncingEditor, baseOnly;
    readonly List<KeyboardLook> past=[], future=[];
    readonly Dictionary<string,Button> groups=[],swatches=[];
    readonly TextBox hexBox=new(){Width=92,Height=33,MaxLength=7,ToolTip="Hex colour · Enter to apply"};
    readonly Button customColour=new(){Content="Custom…",Padding=new Thickness(10,8,10,8),Margin=new Thickness(4,0,8,0)};
    string? picked;
    bool Whole => selection.Count==KeyboardGroups.All.Count;
    bool Editable => look.Effect is "Fixed" or "Wave" or "Off";
    bool Different => editing>=0 && editing<draft.Length &&
        (Stored is not {} original || !look.Same(FromProfile(original)));
    static KeyboardLook FromProfile(Profile p) => new(p.Zones.FirstOrDefault(x=>x.Device=="G512")??new Zone("G512",0,"Unchanged"),p.Keyboard);

    void InitBoard()
    {
        SizeChanged+=(_,_)=>KeyView.MaxHeight=Math.Clamp(ActualHeight-510,172,270);
        Strength.LostMouseCapture+=(_,_)=>sliding=false;
        EffectMenu.ItemsSource=new[]{"Fixed","Wave","Cycle","Breathing","Off","Unchanged"};
        foreach(var name in KeyboardGroups.Named.Keys.Append("Base"))
        {
            var button=new Button{Content=name,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,5,4),FontSize=13};
            button.Click+=(_,_)=>SelectGroup(name,Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
            if(name=="Base")button.ToolTip="Change the background without replacing painted keys";
            groups.Add(name,button);
            GroupBar.Children.Add(button);
        }
        foreach(var hex in new[]{"#FF5367","#FF9042","#FFDC48","#87EC58","#37E2A3","#00DCFF","#438AFF","#A083FF","#FA67C5","#FFFFFF","#000000"})
        {
            var c=Rgb.Parse(hex);
            var chip=new Button{Background=M.Brushes.Transparent,Width=34,Height=36,Padding=new Thickness(2),
                ToolTip=hex=="#000000" ? "Lights off" : hex};
            var dot=new System.Windows.Shapes.Ellipse{Width=25,Height=25,Fill=new M.SolidColorBrush(M.Color.FromRgb(c.R,c.G,c.B)),
                Stroke=M.Brushes.DimGray,StrokeThickness=1};
            chip.Content=dot;
            System.Windows.Automation.AutomationProperties.SetName(chip,hex);
            chip.Click+=(_,_)=>ColourKeys(hex);
            swatches.Add(hex,chip);Palette.Children.Add(chip);
        }
        customColour.Click+=(_,_)=>{
            var c=Rgb.Parse(picked??look.Base);
            using var picker=new System.Windows.Forms.ColorDialog { FullOpen=true,Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B) };
            if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)
                ColourKeys(new Rgb(picker.Color.R,picker.Color.G,picker.Color.B).ToString());
        };
        Strength.LostMouseCapture+=(_,_)=>sliding=false;
        Palette.Children.Add(customColour);
        Palette.Children.Add(hexBox);
        hexBox.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){ApplyHex();e.Handled=true;}};
        var apply=new Button{Content="Set",Padding=new Thickness(9,8,9,8),Margin=new Thickness(5,0,0,0),ToolTip="Apply hex colour"};
        apply.Click+=(_,_)=>ApplyHex();
        Palette.Children.Add(apply);
        PreviewKeyDown+=(_,e)=>{
            if(!showingKeys || e.OriginalSource is TextBox || EffectMenu.IsDropDownOpen) return;
            if(e.Key==Key.Escape) { if(anchor!=null) Board.ReleaseMouseCapture(); SelectGroup("All keys",false); }
            else if(Keyboard.Modifiers==ModifierKeys.Control)
            {
                if(e.Key==Key.A)SelectGroup("All keys",false);
                else if(e.Key==Key.Z)HistoryClick(UndoInk,e);
                else if(e.Key==Key.Y)HistoryClick(RedoInk,e);

                else return;
                e.Handled=true;
            }
        };
    }

    void LoadBoard(Profile profile)
    {
        look=FromProfile(profile);
        past.Clear(); future.Clear();
        baseOnly=look.Paint is {Overrides.Count:>0,Wave:false}; selection=baseOnly?[]:new(KeyboardGroups.All);
        RefreshBoard();
    }

    void SelectGroup(string group,bool add)
    {
        baseOnly=group=="Base";
        if(baseOnly) selection.Clear();
        else if(add && !Whole) selection.UnionWith(KeyboardGroups.Named[group]);
        else selection=new(KeyboardGroups.Named[group]);
        RefreshBoard();
    }

    void StartBox(object sender,MouseButtonEventArgs e)
    {
        if(!Editable || scene!=null)return;
        Keyboard.ClearFocus();
        anchor=e.GetPosition(Board);
        toggle=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        beforeDrag=toggle && !Whole ? new(selection) : [];
        Board.CaptureMouse();
        MoveBox(sender,e);e.Handled=true;
    }
    void MoveBox(object sender,MouseEventArgs e)
    {
        if(anchor is not Point a || !Board.IsMouseCaptured)return;
        var b=e.GetPosition(Board);
        Marquee.Width=Math.Abs(a.X-b.X);Marquee.Height=Math.Abs(a.Y-b.Y);
        Canvas.SetLeft(Marquee,Math.Min(a.X,b.X));Canvas.SetTop(Marquee,Math.Min(a.Y,b.Y));
        Marquee.Visibility=ShowIf(Marquee.Width+Marquee.Height>6);
        var next=KeyboardGroups.Box(a.X,a.Y,b.X,b.Y);
        if(toggle) next.SymmetricExceptWith(beforeDrag);
        if(selection.SetEquals(next) && !baseOnly)return;
        selection=next; baseOnly=false;
        RefreshBoard();
    }
    void EndBox(object sender,MouseButtonEventArgs e)
    {
        if(anchor==null)return;
        MoveBox(sender,e); Board.ReleaseMouseCapture(); e.Handled=true;
    }
    void CancelBox(object sender,MouseEventArgs e)
    {
        anchor=null; Marquee.Visibility=Visibility.Collapsed;
    }
    void EraseKey(object sender,MouseButtonEventArgs e)
    {
        if(scene!=null)return;
        var p=e.GetPosition(Board);
        CommitLook(look.Erase(KeyboardGroups.Box(p.X,p.Y,p.X,p.Y)));
        e.Handled=true;
    }
    void ResetSelected(object sender,RoutedEventArgs e)=>CommitLook(look.Erase(selection));
    void ApplyHex()
    {
        try { ColourKeys(Rgb.Parse(hexBox.Text.Trim()).ToString()); }
        catch(FormatException){Status.Text="Use six hex digits, e.g. #00DCFF.";hexBox.BorderBrush=M.Brushes.Salmon;hexBox.ToolTip=Status.Text;hexBox.SelectAll();}
    }
    void ColourKeys(string value)
    {
        if(!Palette.IsEnabled || scene!=null)return;
        CommitLook(baseOnly || look.Effect=="Breathing" ? look.Background(value) : look.SetColour(selection,value));
    }
    void EffectSelected(object sender,SelectionChangedEventArgs e)
    {
        if(syncingEditor || EffectMenu.SelectedItem is not string effect)return;
        if(effect is not ("Fixed" or "Wave")) {selection=new(KeyboardGroups.All);baseOnly=false;}
        CommitLook(look.SetEffect(effect));
    }
    void TimingKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){TimingChanged(sender,e);e.Handled=true;}
    }
    void TimingChanged(object sender,RoutedEventArgs e)
    {
        if(syncingEditor || !TimingPanel.IsVisible)return;
        if(double.TryParse(Seconds.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var s)
            && s>=(look.Effect=="Wave"?1:0.1) && s<=65.535 && (look.Effect!="Wave" || s<=60))
            CommitLook(look.Timing((int)Math.Round(s*1000),look.Brightness));
        else {RefreshBoard();Status.Text=look.Effect=="Wave"?"Wave period must be 1–60 seconds.":"Use 0.1–65.535 seconds.";}
    }
    void StrengthChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!syncingEditor && TimingPanel.IsVisible)CommitLook(look.Timing(look.Period,(int)e.NewValue),Strength.IsMouseCaptureWithin);
    }
    bool sliding;
    void CommitLook(KeyboardLook next,bool drag=false)
    {
        if(!look.Same(next))
        {
            if(!drag || !sliding)past.Add(look);
            if(past.Count>80)past.RemoveAt(0);
            future.Clear(); look=next;
        }
        sliding=drag;
        RefreshBoard(); ChangedByUser();
    }
    void HistoryClick(object sender,RoutedEventArgs e)
    {
        var (from,to)=sender==UndoInk?(past,future):(future,past);
        if(from.Count==0)return;
        to.Add(look);look=from[^1];from.RemoveAt(from.Count-1);sliding=false;
        if(!Editable || baseOnly && look.Paint==null){selection=new(KeyboardGroups.All);baseOnly=false;}
        RefreshBoard(); ChangedByUser();
    }
    void PickGroup(object sender,RoutedEventArgs e)
    {
        var menu=new System.Windows.Controls.ContextMenu{PlacementTarget=ByColour,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        foreach(var group in KeyboardGroups.All.Where(id=>look.Effect!="Wave" || look.Paint!.Overrides.ContainsKey(id)).GroupBy(look.Colour).OrderByDescending(g=>g.Count()))
        {
            var hex=group.Key.ToString();
            var item=new System.Windows.Controls.MenuItem{Header=$"{hex}    ·    {group.Count()} {(group.Count()==1?"key":"keys")}",Icon=new System.Windows.Shapes.Ellipse{Width=13,Height=13,Fill=Swatch(hex),Stroke=M.Brushes.Gray}};
            item.Click+=(_,_)=>{baseOnly=false;selection=new(group);RefreshBoard();};
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
    void RefreshBoard()
    {
        syncingEditor=true;
        custom=look.Paint;
        EffectMenu.SelectedItem=look.Effect;
        bool dynamic=look.Effect is "Wave" or "Breathing" or "Cycle";
        TimingPanel.Visibility=ShowIf(dynamic);
        Seconds.Text=(look.Period/1000d).ToString("0.###",CultureInfo.CurrentCulture);
        Strength.Value=look.Brightness;
        PowerLabel.Text=look.Brightness+"%";
        UndoInk.IsEnabled=past.Count!=0; RedoInk.IsEnabled=future.Count!=0;
        GroupBar.Visibility=ShowIf(Editable);
        groups["Base"].Visibility=ShowIf(look.Paint is {Overrides.Count:>0,Wave:false});
        if(baseOnly && groups["Base"].Visibility!=Visibility.Visible){baseOnly=false;selection=new(KeyboardGroups.All);}
        string? groupName=null;
        foreach(var (name,button) in groups)
        {
            var chosen=name=="Base" ? baseOnly : selection.SetEquals(KeyboardGroups.Named[name]);
            if(chosen)groupName=name;
            button.Background=(M.Brush)Resources[chosen?"Accent":"Inactive"];
            button.Foreground=chosen?M.Brushes.Black:M.Brushes.White;
        }
        var wholeWave=Whole && look.Effect=="Wave";
        var locked=look.Effect is "Cycle" or "Unchanged";
        Palette.Visibility=ShowIf(!locked);
        Palette.IsEnabled=!locked && (selection.Count>0 || baseOnly);
        ByColour.Visibility=ShowIf(look.Paint?.Overrides.Count>0);
        EraseSelection.Visibility=ShowIf(look.Paint!=null);
        EraseSelection.IsEnabled=look.Paint!=null && selection.Any(look.Paint.Overrides.ContainsKey);
        SelectionLabel.Text=locked ? (look.Effect=="Cycle"?"Cycles through the spectrum":"Leave lighting to the keyboard")
            : wholeWave?"Select keys to paint over the wave, or replace it with a solid colour"
            : Whole?(look.Paint?.Overrides.Count>0?"All keys · replaces painted colours":"Entire keyboard"):baseOnly?"Base colour · keep painted keys"
            : selection.Count==0?"Select a key or group"
            : selection.Count==1?"Key   "+G512Layout.Caps.First(k=>selection.Contains(k.Usage)).Legend
            : (groupName==null?"":groupName+"   ·   ")+selection.Count+" keys selected";
        var colours=selection.Select(look.Colour).Distinct().Take(2).ToArray();
        picked=baseOnly?look.Base:colours.Length==1 && !(look.Effect=="Wave" && selection.Any(id=>!look.Paint!.Overrides.ContainsKey(id))) ? colours[0]:null;
        hexBox.ClearValue(TextBox.BorderBrushProperty);
        hexBox.Text=picked??"";
        foreach(var (hex,button) in swatches)
        {
            var dot=(System.Windows.Shapes.Ellipse)button.Content;
            dot.Stroke=hex==picked?M.Brushes.White:M.Brushes.DimGray;
            dot.StrokeThickness=hex==picked?3:1;
        }
        syncingEditor=false;
        UpdateKeyboard();
    }
}
