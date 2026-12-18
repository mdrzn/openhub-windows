using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using ComboBox=System.Windows.Controls.ComboBox;
using OpenHub.Core.Features;

namespace OpenHub.App;

public partial class MainWindow
{
    static (int Level,bool Muted) SpeakerOutput(int? value=null,bool? muted=null)
    {
        var volume=G733Audio.Find(true,"G560");
        try
        {
            var id=Guid.NewGuid();
            if(value is >=0 and <=100)volume.SetMasterVolumeLevelScalar(value.Value/100f,ref id);
            if(muted.HasValue)volume.SetMute(muted.Value,ref id);
            volume.GetMasterVolumeLevelScalar(out float actual);
            volume.GetMute(out var silent);
            return ((int)Math.Round(actual*100),silent);
        }
        finally{Marshal.ReleaseComObject(volume);}
    }

    void SoundClick(object sender,RoutedEventArgs args)
    {
        StartStudio("Speakers");
        studioReturn=()=>ShowDevice("G560");
        StudioTabs.Children.Add(CommandButton("Sound",()=>{},true));
        StudioTabs.Children.Add(CommandButton("Lighting",()=>Navigate(nav["G560"],args)));
        Banner("G560","G560   /   Sound","Changes here apply across profiles. Headset volume stays separate.","#7D411A");
        var grid=Columns();
        var output=Card(grid,"Output");
        var bass=Card(grid,"Subwoofer",1);
        var status=CopyText("");
        StudioFooter.Children.Add(status);
        try{
            var initial=SpeakerOutput();
            var volume=Level(output,"Windows volume",0,100,initial.Level,"%");
            var buttons=new WrapPanel();
            var mute=new Button{Content=initial.Muted?"Unmute":"Mute"};
            void Set(int? level,bool? silent){
                if(inspect)return;
                try{
                    var actual=SpeakerOutput(level,silent);
                    volume.Value=actual.Level;
                    mute.Content=actual.Muted?"Unmute":"Mute";
                    status.Text=$"G560   ·   {actual.Level}%   ·   "+(actual.Muted?"Muted":"Sound on");
                }catch(Exception ex){status.Text=ex.Message;}
            }
            buttons.Children.Add(CommandButton("Apply volume",()=>Set((int)volume.Value,null),true));
            mute.Click+=(_,_)=>Set(null,mute.Content.ToString()=="Mute");
            mute.Margin=new Thickness(0,0,7,0);
            buttons.Children.Add(mute);
            buttons.Children.Add(CommandButton("Read level",()=>Set(null,null)));
            output.Children.Add(buttons);
            output.IsEnabled=!inspect;
        }catch(Exception ex){output.Children.Add(CopyText(ex.Message));}

        var mode=new ComboBox{ItemsSource=new[]{"Auto · day / night","Fixed level","Stop adjusting"},SelectedIndex=BassMode=="Auto"?0:BassMode=="Off"?2:1,Margin=new Thickness(0,0,0,8)};
        bass.Children.Add(mode);
        var fixedPanel=new StackPanel();bass.Children.Add(fixedPanel);
        var manual=Level(fixedPanel,"Bass level",0,100,int.TryParse(BassMode,out var v)?v:int.TryParse(BassState.TrimEnd('%'),out v)?v:70,"%");
        var schedule=new StackPanel();bass.Children.Add(schedule);
        var day=Level(schedule,"Day    09:00 – 23:00",0,100,bassPlan.Day,"%");
        var night=Level(schedule,"Night    23:00 – 09:00",0,100,bassPlan.Night,"%");
        var info=CopyText("Keep the current subwoofer level until you choose another mode.");bass.Children.Add(info);
        void ChangeMode(){
            fixedPanel.Visibility=ShowIf(mode.SelectedIndex==1);
            schedule.Visibility=ShowIf(mode.SelectedIndex==0);
            info.Visibility=ShowIf(mode.SelectedIndex==2);
        }
        mode.SelectionChanged+=(_,_)=>ChangeMode();ChangeMode();
        var apply=CommandButton("Save bass settings",()=>{
            try{
                if(inspect||updatingFirmware)return;
                if(mode.SelectedIndex==0)SaveBassPlan(new((int)day.Value,(int)night.Value));
                ChooseBass(mode.SelectedIndex switch{0=>"Auto",1=>((int)manual.Value).ToString(),_=>"Off"});
                status.Text=enabled?"Bass settings saved.":"Settings saved. Enable control to apply.";
            }catch(Exception ex){status.Text=ex.Message;}
        },true);
        apply.Margin=new Thickness(0,10,0,0);bass.Children.Add(apply);
        bass.IsEnabled=!inspect;
        var state=CopyText("");state.Margin=new Thickness(0,20,0,0);output.Children.Add(state);
        studioRefresh=()=>state.Text="Subwoofer    ·    "+BassState+"    /    "+(BassMode=="Auto"?"Auto":BassMode=="Off"?"Unmanaged":"Fixed");
        studioRefresh();
        var effects=Card(StudioBody,"Audio processing");
        effects.Children.Add(CopyText("10-band EQ and DTS surround are unavailable in OpenHub on this firmware. Windows audio enhancements are unchanged."));
    }
}
