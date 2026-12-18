using System.Windows;
using OpenHub.Core;
using OpenHub.Hid;
using ComboBox=System.Windows.Controls.ComboBox;
using TextBox=System.Windows.Controls.TextBox;

namespace OpenHub.App;

public partial class MainWindow
{
    CancellationTokenSource? supportSession;

    async void DeviceSupportClick(object sender,RoutedEventArgs e)
    {
        StartStudio("Community device support");
        var session=supportSession=new CancellationTokenSource();
        var token=session.Token;
        StudioTabs.Children.Add(CommandButton("Rescan",()=>DeviceSupportClick(sender,e)));
        var grid=Columns(.9,1.1);
        var steps=Card(grid,"1   Choose your Logitech device");
        var preview=Card(grid,"2   Review your report",1);
        var status=CopyText("Looking for HID++ interfaces…");
        steps.Children.Add(status);
        HidppInterface[] endpoints;
        try
        {
            endpoints=await Task.Run(()=>HidppEnumerator.Find()
                .OrderBy(x=>DeviceCatalog.Find(x.ProductId)!=null).ToArray());
        }
        catch { status.Text="Unable to list interfaces. Connect your device and rescan.";return; }
        if(token.IsCancellationRequested)return;
        if(endpoints.Length==0)
        {
            status.Text="No compatible device found. Wake it, connect the USB cable or receiver and choose Rescan. Cameras are excluded.";
            preview.Children.Add(CopyText("You can still help. Reply where you found OpenHub with the model printed on your device, how it connects and the words “No device found”. Leave out your serial number."));
            return;
        }
        status.Text="Wake your device and select it below. Try the first option unless you use a shared USB receiver.";
        var picker=new ComboBox{Margin=new Thickness(0,12,0,10)};
        foreach(var d in endpoints)
            picker.Items.Add($"{d.Product}   ·   {d.ProductId:X4} / {d.UsagePage:X4}");
        picker.SelectedIndex=0;
        steps.Children.Add(picker);
        var mode=new ComboBox{Margin=new Thickness(0,0,0,14)};
        mode.Items.Add("Check this device");
        mode.Items.Add("Check devices on a shared receiver");
        mode.SelectedIndex=0;
        steps.Children.Add(mode);
        var detail=CopyText("");
        steps.Children.Add(detail);
        steps.Children.Add(CopyText("\nOpenHub reads the protocol version and feature table twice. No settings change. Receiver mode includes all responding slots.\n"));
        var result=CopyText("Ready",15,true);
        var output=new TextBox{IsReadOnly=true,Height=185,FontFamily=new("Consolas"),FontSize=12,
            VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,Margin=new Thickness(0,8,0,14)};
        preview.Children.Add(CopyText("Only hardware IDs, protocol, check results and feature codes are included. Nothing is uploaded automatically."));
        preview.Children.Add(output);
        var copy=CommandButton("Copy report",()=>{
            try { System.Windows.Clipboard.SetText(output.Text); result.Text="Copied. Paste into your reply and add your model and connection type."; }
            catch { result.Text="Clipboard busy. Select the report and press Ctrl+C."; }
        });
        string shortReply="";
        var save=CommandButton("Save .txt",()=>{
            var dialog=new Microsoft.Win32.SaveFileDialog{FileName="OpenHub-report.txt", Filter="Text file (*.txt)|*.txt"};
            try
            {
                if(dialog.ShowDialog(this)!=true)return;
                System.IO.File.WriteAllText(dialog.FileName,output.Text);
                result.Text="Saved on your computer. Attach the file to your reply.";
            }
            catch { result.Text="Could not save. Try another folder or copy the report."; }
        });
        var actions=new System.Windows.Controls.WrapPanel();
        actions.Children.Add(copy);
        actions.Children.Add(save);
        var brief=CommandButton("Copy short reply",()=>{
            try { System.Windows.Clipboard.SetText(shortReply); result.Text="Copied for chat. Add your device model before sending."; }
            catch { result.Text="Clipboard busy. Try again."; }
        },true);
        actions.Children.Insert(0,brief);
        preview.Children.Add(actions);
        preview.Children.Add(CopyText("\nReply where you found OpenHub, for example on Reddit. Include your model, how it connects and what you want to control. GitHub is optional."));
        var issue=CommandButton("Optional · GitHub ↗",()=>{
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://github.com/mdrzn/openhub-windows/issues/new?template=device-support.yml"){UseShellExecute=true}); }
            catch { result.Text="Visit github.com/mdrzn/openhub-windows/issues"; }
        });
        issue.Margin=new Thickness(0,10,0,0);
        preview.Children.Add(issue);

        void Reset()
        {
            if(picker.SelectedIndex<0)return;
            var model=DeviceCatalog.Find(endpoints[picker.SelectedIndex].ProductId);
            detail.Text=mode.SelectedIndex==1 ? "The product ID identifies the receiver. Check the slot results below." :
                model==null ? "Unverified interface   ·   Diagnostics only" : $"{model.Title}   ·   Supported model";
            output.Clear();
            copy.IsEnabled=save.IsEnabled=brief.IsEnabled=false;
            result.Text="Ready";
        }
        picker.SelectionChanged+=(_,_)=>Reset();
        mode.SelectionChanged+=(_,_)=>Reset();
        Reset();
        var runCheck=CommandButton("Run read-only checks",()=>{},true);
        steps.Children.Add(runCheck);
        result.Margin=new Thickness(0,14,0,0);
        steps.Children.Add(result);
        CancellationTokenSource? running=null;
        runCheck.Click+=async (_,_)=>{
            if(running!=null){running.Cancel();return;}
            Reset();
            var d=endpoints[picker.SelectedIndex];
            bool slots=mode.SelectedIndex==1;
            using var attempt=CancellationTokenSource.CreateLinkedTokenSource(token);
            running=attempt;
            picker.IsEnabled=mode.IsEnabled=false;
            runCheck.Content="Cancel";
            var progress=new Progress<string>(text=>{if(running==attempt && !token.IsCancellationRequested)result.Text=text;});
            try
            {
                var checks=await Task.Run(()=>CommunityCheck.Run(d,slots,progress,attempt.Token));
                if(attempt.IsCancellationRequested)return;
                output.Text=CommunityCheck.Report(d.ProductId,d.UsagePage,checks);
                shortReply=CommunityCheck.ShortReply(d.ProductId,d.UsagePage,checks);
                copy.IsEnabled=save.IsEnabled=brief.IsEnabled=true;
                int stable=checks.Count(c=>c.State==OpenHub.Hid.CheckState.Stable);
                result.Text=stable>0 ? $"Passed on {stable} device(s). Both reads matched. Controls have not been tested." :
                    slots ? "No stable table. Wake paired devices and retry, or try direct mode." :
                    "No stable table. Wake the device and retry. For a wireless receiver try receiver mode.";
            }
            catch(OperationCanceledException){result.Text=attempt.IsCancellationRequested?"Cancelled.":"Time limit reached. Retry with the device awake.";}
            catch {result.Text="Interface unavailable. Rescan and try again.";}
            finally { running=null; picker.IsEnabled=mode.IsEnabled=true; runCheck.Content="Run again"; }
        };
    }
}
