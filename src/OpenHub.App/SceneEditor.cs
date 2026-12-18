using OpenHub.Core.Features;
using System.Windows;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using TextBox=System.Windows.Controls.TextBox;
using M=System.Windows.Media;

namespace OpenHub.App;

public partial class MainWindow
{
    Scene? scene;
    SceneMode sceneChoice=SceneMode.Wave;
    int seconds=6, intensity=30;
    string sceneColour="#30BDA3";

    void SceneClick(object sender,RoutedEventArgs e)
    {
        if(scene!=null){StopScene();return;}
        StartStudio("Sync lighting",true);
        var devices=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=4};
        StudioBody.Children.Add(devices);
        foreach(var id in order.Where(id => OpenHub.Core.DeviceCatalog.Zones(id)>0)){
            var stack=new StackPanel();
            stack.Children.Add(new System.Windows.Controls.Image{Height=86,Source=photos[id].Source,Margin=new Thickness(0,0,0,7)});
            var name=CopyText(ModelName(id),15,true);name.TextAlignment=TextAlignment.Center;
            var state=CopyText(unavailable.Contains(id)?details[id].Text:"Connected",12);state.TextAlignment=TextAlignment.Center;
            stack.Children.Add(name);stack.Children.Add(state);
            devices.Children.Add(new Border{Child=stack,Background=Swatch("#171A1F"),Padding=new Thickness(12),CornerRadius=new CornerRadius(14),Margin=new Thickness(3,0,3,14)});
        }
        var grid=Columns();
        var left=Card(grid,"Effect");
        var right=Card(grid,"Fine tune",1);
        var options=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        left.Children.Add(options);
        var description=CopyText("");description.Margin=new Thickness(0,12,0,0);left.Children.Add(description);
        var level=Level(right,"Brightness",1,100,intensity,"%");
        var timing=new StackPanel();right.Children.Add(timing);
        var duration=Level(timing,"Cycle duration",1,60,seconds," s");
        var palette=new WrapPanel();
        var colour=new TextBox{Text=sceneColour,Width=98,MaxLength=7,VerticalContentAlignment=VerticalAlignment.Center};
        foreach(var hex in swatches.Keys.Take(9)){
            var dot=new Button{Width=28,Height=28,Padding=new Thickness(0),Background=Swatch(hex),ToolTip=hex,Margin=new Thickness(0,3,5,3)};
            dot.Click+=(_,_)=>colour.Text=hex;palette.Children.Add(dot);
        }
        palette.Children.Add(colour);right.Children.Add(palette);
        var note=CopyText("");
        var start=CommandButton("Start sync",()=>{
            try{
                if(scene!=null){StopScene();return;}
                if(ghub.IsRunning || !enabled || busy || inspect || releasing || updatingFirmware)throw new InvalidOperationException("Enable device control first.");
                var next=new Scene(sceneChoice,palette.IsVisible?Rgb.Parse(colour.Text.Trim()):default,(int)duration.Value*1000,(int)level.Value);
                next.Validate();scene=next;
                SyncButton.Content="Stop sync";applied=null;UpdateMode();LightingChanged();
                note.Text="Sync active. Stop to restore the current profile.";
                studioRefresh?.Invoke();
            }catch(Exception ex){note.Text=ex.Message;}
        },true);
        var bar=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(start,Dock.Right);
        bar.Children.Add(start);bar.Children.Add(note);StudioFooter.Children.Add(bar);
        var buttons=new Dictionary<SceneMode,Button>();
        void Select(SceneMode mode){
            sceneChoice=mode;
            foreach(var (id,b) in buttons){
                b.Background=(M.Brush)Resources[id==mode?"Accent":"Inactive"];
                b.Foreground=id==mode?M.Brushes.Black:M.Brushes.White;
            }
            palette.Visibility=ShowIf(mode is SceneMode.Pulse or SceneMode.Playback);
            timing.Visibility=ShowIf(mode is SceneMode.Wave or SceneMode.Pulse);
            description.Text=mode switch{
                SceneMode.Screen=>"Match the average colour of 15 points on your main display. No screenshots saved.",
                SceneMode.Playback=>"Respond to playback volume. No microphone or recording.",
                SceneMode.Pulse=>"Breathe in a single colour across your devices.",
                _=>"Move a spectrum of colours across your devices."};
            note.Text=enabled?"Replaces profile lighting temporarily, including zones set to Off.":"Enable device control to start.";
        }
        foreach(var mode in Enum.GetValues<SceneMode>()){
            var b=CommandButton(mode==SceneMode.Playback?"Audio":mode.ToString(),()=>Select(mode));
            b.Margin=new Thickness(0,0,7,7);b.Height=48;
            options.Children.Add(b);buttons.Add(mode,b);
        }
        Select(sceneChoice);
        level.ValueChanged+=(_,_)=>intensity=(int)level.Value;
        duration.ValueChanged+=(_,_)=>seconds=(int)duration.Value;
        colour.TextChanged+=(_,_)=>sceneColour=colour.Text;
        studioRefresh=()=>{
            start.Content=scene!=null?"Stop sync":"Start sync";
            start.IsEnabled=scene!=null || enabled && !busy && !inspect && !updatingFirmware;
            grid.IsEnabled=scene==null;
        };
        studioRefresh();
    }
    void StopScene()
    {
        scene=null;SyncButton.Content="Sync lighting";applied=null;UpdateMode();LightingChanged();
        if(Studio.IsVisible && StudioTitle.Text=="Sync lighting")SceneClick(this,new RoutedEventArgs());
    }
}
