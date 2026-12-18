using OpenHub.Core.Features;
using OpenHub.Core.Profiles;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using M=System.Windows.Media;
using Image=System.Windows.Controls.Image;
using Point=System.Windows.Point;
using Button=System.Windows.Controls.Button;

namespace OpenHub.App;

public partial class MainWindow
{
    static M.SolidColorBrush PreviewColour(Zone? zone,int index,bool animate)
    {
        var hex=zone?.Mode switch {
            "Fixed" or "Breathing"=>zone.Color,
            "Cycle"=>KeyPaint.Spectrum(index*.35,zone.Brightness).ToString(),
            _=>"#101215"
        };
        var brush=Swatch(hex).Clone();
        if(animate && zone?.Mode is "Cycle" or "Breathing"){
            var frames=new ColorAnimationUsingKeyFrames{
                Duration=TimeSpan.FromMilliseconds(zone.Period),RepeatBehavior=RepeatBehavior.Forever
            };
            for(int i=0;i<=12;i++){
                double phase=i/12d;
                var rgb=zone.Mode=="Cycle"?KeyPaint.Spectrum(phase,zone.Brightness):Rgb.Parse(hex);
                double strength=zone.Mode=="Cycle"?1:zone.Brightness/100d*(.5+.5*Math.Cos(phase*2*Math.PI));
                var color=M.Color.FromRgb((byte)(rgb.R*strength),(byte)(rgb.G*strength),(byte)(rgb.B*strength));
                frames.KeyFrames.Add(new LinearColorKeyFrame(color,KeyTime.FromPercent(phase)));
            }
            Timeline.SetDesiredFrameRate(frames,15);
            brush.BeginAnimation(M.SolidColorBrush.ColorProperty,frames);
        }
        return brush;
    }

    void FitStage()
    {
        if(!LightPanel.IsVisible)return;
        var chrome=currentDevice=="G733"?197:143;
        ArtFrame.Height=Math.Clamp(Workspace.ActualHeight-chrome,347,689);
    }

    string? stageKey;
    void RefreshStage()
    {
        if(!LightPanel.IsVisible || WindowState==WindowState.Minimized ||
            currentDevice is not ("G502" or "G560" or "G733")){
            LightStage.Children.Clear();
            stageKey=null;
            return;
        }
        FitStage();
        var zones=CurrentZones();
        LightStatus.Text=details[currentDevice].Text;
        LightModel.Text=ModelName(currentDevice);
        var key=currentDevice+ZoneIndex+string.Join("|",zones.Select(z=>z.ToString()));
        if(stageKey==key)return;
        stageKey=key;
        LightStage.Children.Clear();
        bool animate=SystemParameters.ClientAreaAnimation;
        var colours=zones.ToDictionary(z=>z.Index,z=>PreviewColour(z,z.Index,animate));
        var active=SelectedZones().FirstOrDefault(z=>z.Mode is "Fixed" or "Breathing" or "Cycle");
        var tint=active?.Mode switch {
            "Cycle"=>"#29BDD7",null=>"#516270",_=>active.Color
        };
        var colour=Swatch(tint).Color;
        LightBackdrop.Background=new M.RadialGradientBrush(
            M.Color.FromRgb((byte)(23+colour.R*.43),(byte)(29+colour.G*.43),(byte)(34+colour.B*.43)),
            M.Color.FromRgb(15,18,23)){Center=new(.5,.52),GradientOrigin=new(.5,.52),RadiusX=.56,RadiusY=.55};
        if(!art.TryGetValue(currentDevice,out var shell)||shell==null){
            LightStage.Children.Add(CopyText("Artwork unavailable",16));return;
        }
        void Add(FrameworkElement element,double x,double y){
            Canvas.SetLeft(element,x);Canvas.SetTop(element,y);LightStage.Children.Add(element);
        }
        void Photo(M.ImageSource source,double x,double y,double w,double h){
            var photo=new Image{Source=source,Width=w,Height=h,Stretch=M.Stretch.Uniform};
            M.RenderOptions.SetBitmapScalingMode(photo,M.BitmapScalingMode.HighQuality);
            Add(photo,x,y);
        }
        M.SolidColorBrush Ink(int index)=>colours.GetValueOrDefault(index)??M.Brushes.Transparent;
        void Glow(int index,double x,double y,double w,double h,double opacity){
            if(zones.FirstOrDefault(z=>z.Index==index)?.Mode is not ("Fixed" or "Cycle" or "Breathing"))return;
            var glow=new System.Windows.Shapes.Ellipse{Width=w,Height=h,Fill=Ink(index),Opacity=opacity,
                OpacityMask=new M.RadialGradientBrush(M.Colors.White,M.Colors.Transparent)};
            Add(glow,x-w/2,y-h/2);
        }
        void Target(int index,double x,double y,double w,double h)
        {
            if(!colours.ContainsKey(index))return;
            var target=new System.Windows.Shapes.Rectangle{Width=w,Height=h,Fill=M.Brushes.Transparent,
                Cursor=System.Windows.Input.Cursors.Hand, ToolTip=ZoneName(index)};
            target.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;zoneIndex[currentDevice]=index;DrawZones();};
            Add(target,x,y);
        }
        void Pin(int index,double x,double y,double left,double top){
            if(!colours.ContainsKey(index))return;
            bool selected=ZoneIndex==index;
            var line=new System.Windows.Shapes.Line{X1=x,Y1=y,X2=left<x?left+92:left,Y2=top+15,
                Stroke=selected?(M.Brush)Resources["Accent"]:Swatch("#AFBAC6"),Opacity=.78,StrokeThickness=1};
            Add(line,0,0);
            void Select(){zoneIndex[currentDevice]=index;DrawZones();}
            var marker=new Button{Width=22,Height=22,Background=M.Brushes.Transparent,Padding=new Thickness(0),
                Content=new System.Windows.Shapes.Ellipse{Width=11,Height=11,Stroke=M.Brushes.White,StrokeThickness=1.5,Fill=Ink(index)},
                ToolTip=ZoneName(index)};
            System.Windows.Automation.AutomationProperties.SetName(marker,"Select "+ZoneName(index));
            marker.Click+=(_,_)=>Select();Add(marker,x-11,y-11);
            var label=CommandButton(ZoneName(index),Select,selected);
            label.Width=92;label.Height=30;label.Padding=new Thickness(3);label.FontSize=13;
            if(!selected)label.Background=Swatch("#212832");
            Add(label,left,top);
        }
        if(currentDevice=="G502"){
            Photo(MousePhoto(shell,animate),143,0,194,377);
            Target(0,170,182,28,49);Target(1,201,240,40,44);
            Pin(0,166,208,20,155);
            Pin(1,246,264,365,222);
        }else if(currentDevice=="G733"){
            var drawing=new M.DrawingGroup();
            using(var dc=drawing.Open()){
                dc.DrawRectangle(Ink(0),null,new Rect(1305,1500,122,158));
                dc.DrawRectangle(Ink(1),null,new Rect(1220,1658,148,280));
                dc.DrawImage(shell,new Rect(0,0,2400,2400));
            }
            Photo(new M.DrawingImage(drawing),5,-34,465,465);
            Target(0,256,251,33,36);Target(1,235,287,38,56);
            Pin(0,280,272,372,206);
            Pin(1,257,312,353,320);
        }else{
            for(int i=0;i<2;i++){
                double x=i==0?121:359;
                Glow(i+2,x,145,237,265,.94);
                Glow(i,x,263,214,85,.78);
            }
            Photo(shell,17,70,446,229);
            for(int i=0;i<2;i++){
                double x=i==0?121:359;
                Glow(i,x,269,133,19,.78);
                Target(i,x-95,201,190,92);Target(i+2,x-95,71,190,130);
                Pin(i,x,269,i==0?25:363,323);
                Pin(i+2,x,100,i==0?25:363,28);
            }
        }
    }
}
