using System.Windows;
using System.Windows.Controls;

namespace OpenHub.App;

public partial class MainWindow
{
    static readonly (string Id,string Text)[] bassChoices=[
        ("Auto","Auto · day / night"),("70","Day · 70%"),("35","Night · 35%"),("Off","Keep current level")];
    HeadphoneMonitor? volumeMonitor;
    bool updatingAudio;

    internal void AttachVolumeMonitor(HeadphoneMonitor monitor)
    {
        volumeMonitor=monitor;
        RefreshAudioTools();
    }

    void RefreshAudioTools()
    {
        updatingAudio=true;
        try
        {
            BassTools.Visibility=Visibility.Collapsed;
            VolumeTools.Visibility=ShowIf(currentDevice=="G733");
            BassChoice.ItemsSource??=bassChoices.Select(mode=>mode.Text).ToArray();
            BassChoice.SelectedIndex=Array.FindIndex(bassChoices,v=>v.Id==BassMode);
            BassChoice.IsEnabled=!inspect && !updatingFirmware;
            BassInfo.Text=BassMode=="Off"?"No automatic adjustment":
                !enabled?"Applies when control is enabled":BassState;
            VolumeToggle.IsEnabled=!inspect && volumeMonitor!=null;
            VolumeToggle.IsChecked=volumeMonitor?.Enabled??false;
            VolumeTest.IsEnabled=!inspect && volumeMonitor?.Available==true;
        }
        finally { updatingAudio=false; }
    }

    void SelectBass(object sender,SelectionChangedEventArgs e)
    {
        if(updatingAudio || inspect || BassChoice.SelectedIndex<0)return;
        try { ChooseBass(bassChoices[BassChoice.SelectedIndex].Id); }
        catch(Exception ex) { System.Windows.MessageBox.Show(this,ex.Message,"Subwoofer"); }
        RefreshAudioTools();
    }

    void ToggleOverlay(object sender,RoutedEventArgs e)
    {
        if(inspect || volumeMonitor==null)return;
        var requested=VolumeToggle.IsChecked==true;
        volumeMonitor.SetEnabled(requested);
        RefreshAudioTools();
        if(requested!=volumeMonitor.Enabled)
            System.Windows.MessageBox.Show(this,"Unable to save overlay preference.","Headset");
    }
    void ShowVolume(object sender,RoutedEventArgs e)=>volumeMonitor?.Preview();
}
