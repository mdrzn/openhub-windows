using OpenHub.Core.Features;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using M=System.Windows.Media;
using Image=System.Windows.Controls.Image;
using Button=System.Windows.Controls.Button;
using VerticalAlignment=System.Windows.VerticalAlignment;
using HorizontalAlignment=System.Windows.HorizontalAlignment;
using Orientation=System.Windows.Controls.Orientation;
using Point=System.Windows.Point;
using Ellipse=System.Windows.Shapes.Ellipse;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly Dictionary<string,TextBlock> summaries=[],dockText=[];
    readonly Dictionary<string,Image> thumbnails=[];
    readonly Dictionary<string,List<M.RadialGradientBrush>> cardLights=[];
    readonly Dictionary<string,Image> photos=[];
    readonly StackPanel boardColours=new(){Orientation=Orientation.Horizontal};
    readonly string[] order=OpenHub.Core.DeviceCatalog.All.Select(d=>d.Model).ToArray();
    readonly Dictionary<string,Button> deviceCards=[];
    string[] visibleModels=[];
    HashSet<string>? connected;
    int unknownCount;
    string? hero;
    string? renderedBoard;
    string? stageSignature;

    void WindowButton(object sender,RoutedEventArgs e)
    {
        if(sender==Exit)Close();
        else if(sender==Min)WindowState=WindowState.Minimized;
        else WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    }
    void ToggleOptions(object sender,RoutedEventArgs e)=>OptionsBar.Visibility=ShowIf(!OptionsBar.IsVisible);
    void InitGallery()
    {
        StateChanged+=(_,_)=>{
            bool full=WindowState==WindowState.Maximized;
            Shell.Margin=new Thickness(full?SystemParameters.WindowResizeBorderThickness.Left+4:0);
            Max.Content=full?"\uE923":"\uE922";
        };
        // A small tiled texture avoids banding without a continuously running effect.
        var pixels=new byte[128*128];
        new Random(12).NextBytes(pixels);
        HeroImage.IsVisibleChanged+=(_,_)=>RefreshHeroMouse();
        StateChanged+=(_,_)=>RefreshHeroMouse();
        var grain=M.Imaging.BitmapSource.Create(128,128,96,96,M.PixelFormats.Gray8,null,pixels,128);
        grain.Freeze();
        Grain.Fill=new M.ImageBrush(grain){TileMode=M.TileMode.Tile,ViewportUnits=M.BrushMappingMode.Absolute,Viewport=new Rect(0,0,128,128)};
        foreach(var id in order)MakeCard(id);
        LayoutDevices();
        PreviewKeyDown+=(_,e)=>{
            if(Profiles.IsDropDownOpen || applyCommand!=null)return;
            if(e.SystemKey==System.Windows.Input.Key.Left && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Alt)
            {
                if(Studio.IsVisible)ReturnStudio(this,e);else if(Workspace.IsVisible)BackClick(this,e);else HomeClick(this,e);
                e.Handled=true;
                return;
            }
            if(Studio.IsVisible)
            {
                if(e.Key==System.Windows.Input.Key.Escape){ReturnStudio(this,e);e.Handled=true;}
                return;
            }
            if(Workspace.IsVisible)return;
            if(e.Key==System.Windows.Input.Key.Escape)HomeClick(this,e);
            else if(hero!=null && e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right)
                CycleDevice(e.Key==System.Windows.Input.Key.Left?PreviousDevice:this,e);
            else return;
            e.Handled=true;
        };
        HomeClick(this,new RoutedEventArgs());
        if(!enabled && !resumeLive)OptionsBar.Visibility=Visibility.Visible;
    }
    static string ModelName(string id)=>OpenHub.Core.DeviceCatalog.All.Single(d=>d.Model==id).Title;
    void MakeCard(string id)
    {

        var grid=new Grid{Margin=new Thickness(19,15,19,15)};
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        grid.RowDefinitions.Add(new());
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var title=new StackPanel();
        var label=new StackPanel{Orientation=Orientation.Horizontal};
        label.Children.Add(new TextBlock{Text=ModelName(id),FontSize=22,FontWeight=FontWeights.SemiBold});
        var dot=new Ellipse{Width=8,Height=8,Fill=M.Brushes.SandyBrown,Margin=new Thickness(10,0,0,0)};
        dot.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=draftMarks[id]});
        label.Children.Add(dot);
        title.Children.Add(label);
        summaries[id]=new TextBlock{Foreground=(M.Brush)Resources["Hint"],FontSize=15,Margin=new Thickness(0,3,0,0),TextTrimming=TextTrimming.CharacterEllipsis};
        title.Children.Add(summaries[id]);
        grid.Children.Add(title);
        grid.Children.Add(new TextBlock{Text="\uE72A",FontFamily=new M.FontFamily("Segoe MDL2 Assets"),FontSize=19,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,6,0,0)});
        var photo=photos[id]=new Image{Source=art[id],Stretch=M.Stretch.Uniform,Margin=new Thickness(4,id=="G512"?-23:6,4,0)};
        M.RenderOptions.SetBitmapScalingMode(photo,M.BitmapScalingMode.HighQuality);
        if(id is "G502" or "G560")
        {
            cardLights[id]=[];
            foreach(double x in id=="G560"?new[]{.26,.74}:new[]{.5})
            {
                var center=new Point(x,id=="G560"?.72:.78);
                var glow=new M.RadialGradientBrush{Center=center,GradientOrigin=center,RadiusX=id=="G560"?.31:.52,RadiusY=.29};
                var stop=new M.GradientStop(M.Colors.Transparent,0);
                cardLights[id].Add(glow);
                glow.GradientStops.Add(stop);
                glow.GradientStops.Add(new M.GradientStop(M.Colors.Transparent,1));
                var halo=new Border{Background=glow,Margin=new Thickness(-12,0,-12,-12)};
                Grid.SetRow(halo,1);grid.Children.Add(halo);
            }
        }
        if(id=="G733")photo.RenderTransform=new M.ScaleTransform(1.13,1.13,.0,.0);
        photo.RenderTransformOrigin=new Point(.5,.5);
        Grid.SetRow(photo,1);grid.Children.Add(photo);
        if(id=="G512"){Grid.SetRow(boardColours,2);grid.Children.Add(boardColours);}
        var button=new Button{Content=grid,Margin=new Thickness(6),Style=(Style)Resources["Tile"]};
        System.Windows.Automation.AutomationProperties.SetName(button,ModelName(id));
        button.Click+=(_,_)=>ShowDevice(id);
        deviceCards[id]=button;
        CardGrid.Children.Add(button);
    }

    void HomeClick(object sender,RoutedEventArgs e)=>Browse(null);
    void ShowDevice(string id)=>Browse(id);
    void Browse(string? id)
    {
        CloseStudio();
        listening?.Cancel();
        hero=id;currentDevice=id??"home";
        LayoutDevices();
        Workspace.Visibility=EditorFooter.Visibility=Visibility.Collapsed;
        KeyboardTools.Visibility=LightPanel.Visibility=Visibility.Collapsed;
        Gallery.Visibility=ShowIf(id==null);Showcase.Visibility=ShowIf(id!=null);
        OptionsBar.Visibility=ShowIf(inspect || !enabled && !resumeLive);
        foreach(var pair in nav)
        {
            pair.Value.BorderBrush=pair.Key==id?(M.Brush)Resources["Accent"]:M.Brushes.Transparent;
            pair.Value.Background=pair.Key==id?Swatch("#1C272A"):M.Brushes.Transparent;
            pair.Value.Foreground=pair.Key==id?(M.Brush)Resources["Accent"]:M.Brushes.White;
        }
        Manage.Foreground=M.Brushes.White;Manage.Background=M.Brushes.Transparent;
        stageSignature=null;
        UpdateKeyboard();LightingChanged();UpdateGallery();
        if(SystemParameters.ClientAreaAnimation && IsVisible)
            (id==null?CardGrid:Stage).BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(165)){FillBehavior=FillBehavior.Stop});
    }

    void BackClick(object sender,RoutedEventArgs e)
    {
        if(nav.ContainsKey(currentDevice)) ShowDevice(currentDevice);
        else HomeClick(sender,e);
    }
    void CycleDevice(object sender,RoutedEventArgs e)
    {
        if(hero==null || visibleModels.Length==0)return;
        int n=Array.IndexOf(visibleModels,hero);
        ShowDevice(visibleModels[(n+visibleModels.Length+(sender==PreviousDevice?-1:1))%visibleModels.Length]);
    }
    void HeroClick(object sender,System.Windows.Input.MouseButtonEventArgs e)=>OpenEditor(Primary,e);
    void OpenEditor(object sender,RoutedEventArgs e)
    {
        if(hero is not {} id)return;
        if(id=="G560"){SoundClick(this,e);return;}
        if(id=="C920"){ManualClick(Camera,e);return;}
        Navigate(nav[id],e);
        if(sender==Secondary)Page(ShortcutPage,e);

    }

    static void SetColours(StackPanel row,string[] colours)
    {
        row.Children.Clear();
        foreach(var hex in colours.Take(7))
        {
            var dot=new Ellipse{Width=row.Name=="HeroSwatches"?22:15,Height=row.Name=="HeroSwatches"?22:15,
                Margin=new Thickness(0,0,10,0),Fill=Swatch(hex),Stroke=Swatch("#47545A"),ToolTip=hex};
            row.Children.Add(dot);
        }
    }

    // Reuse a single frozen drawing for both views. The local G512 artwork has transparent legends.
    void DrawBoardPhoto(string[] colours)
    {
        var key=look.Effect+look.Base+string.Join(",",look.Paint?.Overrides.Select(x=>x.ToString())??[]);
        if(renderedBoard==key)return;
        renderedBoard=key;
        var drawing=new M.DrawingGroup();
        using(var dc=drawing.Open())
        {
            var bounds=new Rect(0,0,804,294);
            dc.DrawRectangle(M.Brushes.Transparent,null,bounds);
            foreach(var k in G512Layout.Caps)
            {
                string hex=look.Effect switch{
                    "Off" or "Unchanged"=>"#14191D",
                    "Wave" or "Cycle" when look.Paint?.Overrides.ContainsKey(k.Usage)!=true => KeyPaint.Spectrum(k.X/804,90).ToString(),
                    _=>look.Colour(k.Usage)};
                dc.DrawRoundedRectangle(Swatch(hex),null,new Rect(k.X+1,k.Y+9,k.Width-2,k.Height-2),4,4);
            }
            if(art["G512"] is {} body)dc.DrawImage(body,bounds);
        }
        var image=new M.DrawingImage(drawing);image.Freeze();
        photos["G512"].Source=image;
        if(thumbnails.TryGetValue("G512",out var thumb))thumb.Source=image;
        SetColours(boardColours,colours);
    }

    // The front HERO image has alpha cutouts for the DPI bars and the G.
    // Paint behind the shell so the artwork itself masks both lights.
    M.ImageSource MousePhoto(M.ImageSource shell,bool animate=false)
    {
        if(Math.Abs(shell.Width/shell.Height-1391d/2700)>.002)return shell;
        var drawing=new M.DrawingGroup();
        using(var dc=drawing.Open())
        {
            void Light(int index,Rect area)
            {
                var zone=zoneDraft.FirstOrDefault(z=>z.Device=="G502" && z.Index==index);
                var brush=PreviewColour(zone,index,animate);
                dc.DrawRectangle(brush,null,area);
            }
            Light(0,new Rect(226,1350,106,280));
            Light(1,new Rect(420,1750,270,275));
            dc.DrawImage(shell,new Rect(0,0,1391,2700));
        }
        var image=new M.DrawingImage(drawing);
        if(image.CanFreeze)image.Freeze();
        return image;
    }

    void RefreshHeroMouse()
    {
        if(hero!="G502" || !photos.TryGetValue("G502",out var photo))return;
        HeroImage.Source=HeroImage.IsVisible && WindowState!=WindowState.Minimized &&
            SystemParameters.ClientAreaAnimation && art["G502"] is {} shell ? MousePhoto(shell,true):photo.Source;
    }

    string? mouseSignature;
    void UpdateMousePhoto()
    {
        if(art["G502"] is not {} shell)return;
        var key=string.Join(",",zoneDraft.Where(z=>z.Device=="G502").Select(z=>$"{z.Index}:{z.Mode}:{z.Color}:{z.Period}:{z.Brightness}"));
        if(mouseSignature==key)return;
        mouseSignature=key;
        var photo=MousePhoto(shell);
        photos["G502"].Source=photo;
        if(thumbnails.TryGetValue("G502",out var thumb))thumb.Source=photo;
        RefreshHeroMouse();
        if(MapCanvas.Children.OfType<Image>().FirstOrDefault() is {} front)front.Source=photo;
    }

    void UpdateGallery()
    {
        Options.ToolTip=Mode.Text+" · Device control and status";
        if(photos.Count!=order.Length || Studio.Visibility==Visibility.Visible || Workspace.Visibility==Visibility.Visible || editing<0 || editing>=draft.Length)return;
        var keyboard=new[]{look.Base}.Concat(look.Paint?.Overrides.Values??Enumerable.Empty<string>()).Distinct().ToArray();
        DrawBoardPhoto(keyboard);
        UpdateMousePhoto();
        foreach(var id in order)
        {
            string status=details[id].Text;
            summaries[id].Text=id switch{
                "G512" when look.Paint!=null => look.Paint.Overrides.Count+" custom keys"+(look.Effect=="Wave"?"  ·  Wave":""),
                "G512"=>look.Effect,
                "G560" when BassState=="Idle"=>BassMode=="Off"?"Manual bass":"Speaker controls",
                "G560"=>"Bass "+BassState+"  ·  "+(BassMode switch{"70"=>"Day","35"=>"Night","Auto"=>"Auto",_=>"Manual"}),
                "C920"=>"Camera controls",
                _=>status};
            if(connected!=null && !connected.Contains(id))summaries[id].Text="Offline";
            else if(unavailable.Contains(id))summaries[id].Text=status;
            summaries[id].ToolTip=status;
            dockText[id].Text=summaries[id].Text;
            if(cardLights.TryGetValue(id,out var halo))
            {
                var lighting=zoneDraft.FirstOrDefault(z=>z.Device==id && z.Mode is "Fixed" or "Breathing");
                var tone=Rgb.Parse(lighting?.Color??"#000000");
                foreach(var brush in halo)
                {
                    brush.GradientStops[0].Color=M.Color.FromArgb((byte)(lighting==null?0:id=="G560"?185:78),tone.R,tone.G,tone.B);
                    brush.GradientStops[1].Color=M.Color.FromArgb(0,tone.R,tone.G,tone.B);
                }
            }
        }
        if(hero is not {} selected)return;
        HeroInfo.Text=selected=="C920"?"HD Pro Webcam":summaries[selected].Text;
        HeroInfo.ToolTip=HeroInfo.Text;
        var colours=selected=="G512"?keyboard:zoneDraft.Where(z=>z.Device==selected && z.Mode is "Fixed" or "Breathing").Select(z=>z.Color).Distinct().ToArray();
        var signature=selected+renderedBoard+string.Join(",",colours);
        if(stageSignature==signature)return;
        stageSignature=signature;
        HeroName.Text=selected;
        if(selected=="G502")HeroName.Inlines.Add(new System.Windows.Documents.Run(" HERO"){FontSize=21});
        Primary.Content=selected switch{"G512"=>"Edit lighting","G502"=>"Customize","G560"=>"Speaker settings","G733"=>"Headset settings",_=>"Camera controls"};
        Secondary.Content="Shortcuts";Secondary.Visibility=ShowIf(selected is "G502" or "G512");
        HeroImage.Source=photos[selected].Source;
        RefreshHeroMouse();
        var pose=new M.TransformGroup();
        bool board=selected=="G512";
        if(board)pose.Children.Add(new M.SkewTransform(-6,0));
        pose.Children.Add(new M.RotateTransform(board?-4:selected=="G502"?16:0));
        pose.Children.Add(new M.ScaleTransform(board?.98:.89,board?.98:.89));
        HeroImage.RenderTransform=pose;
        SetColours(HeroSwatches,colours);
        var rgb=Rgb.Parse(colours.FirstOrDefault()??"#40CFE4");
        if(rgb.IsBlack)rgb=Rgb.Parse("#536172");
        M.Color Tint(double amount)=>M.Color.FromRgb((byte)(10+rgb.R*amount),(byte)(14+rgb.G*amount),(byte)(18+rgb.B*amount));
        AuraCore.Color=Tint(.72);AuraEdge.Color=Tint(.16);
        FloorLight.Color=M.Color.FromArgb(108,rgb.R,rgb.G,rgb.B);
        HeroSwatches.Visibility=colours.Length==0?Visibility.Hidden:Visibility.Visible;
        Primary.Background=Swatch(rgb.R+rgb.G*2+rgb.B<320?"#60EACD":colours.FirstOrDefault()??"#60EACD");
    }
}
