using OpenHub.Core.Profiles;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using M=System.Windows.Media;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly DispatcherTimer lightTimer=new(){Interval=TimeSpan.FromMilliseconds(85)};
    readonly Dictionary<string,DeviceLighting> sentLights=[];
    readonly HashSet<string> uncertain=[];
    readonly HashSet<(string Exe,string Model)> editedLights=[];
    bool lightWriting, savingLight, previewSuspended;
    string? lightError;
    CancellationTokenSource? lightCancel;

    bool LightingPage => KeyboardTools.Visibility==Visibility.Visible || LightPanel.Visibility==Visibility.Visible;
    Profile? Stored => editing>=0 && editing<draft.Length ? DeviceLighting.Find(saved,draft[editing]) : null;
    DeviceLighting LightDraft(string model) => model=="G512"
        ? new(model,[look.Zone],look.Paint)
        : new(model,zoneDraft.Where(z=>z.Device==model).OrderBy(z=>z.Index).ToArray());
    bool HasChanges(string model) => Stored is {} p && !LightDraft(model).Matches(DeviceLighting.Read(p,model));
    bool IsActiveEdit => enabled && applied!=null && ReferenceEquals(applied,Stored);
    bool CanPreview => LightingPage && IsVisible && WindowState!=WindowState.Minimized && !inspect &&
        IsActiveEdit && scene==null && !sessionLocked && !disconnected && !suspended &&
        !updatingFirmware && !releasing && !quitting && !previewSuspended;

    void InitLighting()
    {
        lightTimer.Tick+=(_,_)=>{lightTimer.Stop();WriteLighting();};
        IsVisibleChanged+=(_,_)=>LightingChanged();
        StateChanged+=(_,_)=>LightingChanged();
        PreviewKeyDown+=(_,e)=>{
            if(applyCommand!=null || e.Handled)return;
            if (e.Key!=System.Windows.Input.Key.S ||
                System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Control || inspect) return;
            e.Handled=true;
            if(!Workspace.IsVisible)return;
            if(!LightingPage){SaveClick(SaveProfiles,e);return;}
            if(hexBox.IsKeyboardFocused && hexBox.Text!=(picked??""))
            {
                ApplyHex();
                if(hexBox.Text!=(picked??""))return;
            }
            if(ZoneHex.IsKeyboardFocused && ZoneHex.Text.Length>0)
            {
                ZoneHexClick(ZoneHex,e);
                if(ZoneHex.BorderBrush==M.Brushes.Salmon)return;
            }
            if(!LightFooter.IsVisible) SaveClick(SaveProfiles,e);
            else if(KeepLight.IsEnabled) KeepLighting(KeepLight,e);
        };
    }

    void ChangedByUser()
    {
        if (editing<0 || editing>=draft.Length || !LightingPage) return;
        var key=(draft[editing].Exe,currentDevice);
        if(HasChanges(currentDevice)) editedLights.Add(key);
        else editedLights.Remove(key);
        previewSuspended=false;
        UpdateKeyboard();
        LightingChanged();
    }

    void LightingChanged()
    {
        lightError=null;
        ShowLightingStatus();
        lightTimer.Stop();
        if (!quitting && !inspect && enabled && scene==null && !releasing && !updatingFirmware)
            lightTimer.Start();
    }

    void ShowLightingStatus()
    {
        if(editing<0 || editing>=draft.Length || savingLight) return;
        bool studio=LightingPage;
        var stored=Stored;
        bool independent=studio && stored!=null && File.Exists(Config);
        LightFooter.Visibility=ShowIf(independent);
        SaveProfiles.Visibility=ShowIf(!independent);
        Status.Visibility=ShowIf(!independent);
        Control.Visibility=ShowIf(!independent || !enabled);
        ReleaseLive.Visibility=ShowIf(independent && enabled);
        ReleaseLive.IsEnabled=Control.IsEnabled && !lightWriting;
        SaveProfiles.Content=inspect?"Read only":editedLights.Count>0?"Save all changes":"Save profiles";
        foreach(var (id,mark) in draftMarks)
            mark.Visibility=ShowIf(editedLights.Contains((draft[editing].Exe,id)));
        if (!independent) return;

        var dirty=HasChanges(currentDevice);
        bool showLive=IsActiveEdit && scene==null && !inspect;
        var state=readings.FirstOrDefault(r=>r.Model==currentDevice)?.State;
        bool unavailable=state!=null && state is not ("Applied" or "Connected");
        KeepLight.IsEnabled=dirty && !inspect;
        RevertLight.IsEnabled=dirty;
        CompareLight.Visibility=ShowIf(dirty && showLive && !unavailable);
        CompareLight.Content=previewSuspended ? "Show edits" : "Compare";
        CompareLight.ToolTip=previewSuspended ? "Preview your draft on the device" : "Show saved lighting on the device without losing your edits";
        var waiting=busy || (IsActiveEdit && scene==null && (NextWrite()?.Model==currentDevice || lightWriting && uncertain.Contains(currentDevice)));
        LightState.Text=lightError!=null ? "Preview unavailable" :
            scene!=null ? "Lighting sync is on" :
            !enabled ? "Preview only" :
            !IsActiveEdit ? "Inactive profile" :
            unavailable ? "Device unavailable" :
            waiting ? "Applying…" :
            dirty ? (previewSuspended ? "Showing saved colours" : "Live preview") : "Saved";
        LightNote.Text=lightError ?? (scene!=null ? "Stop sync to edit lighting" :
            !dirty ? $"{draft[editing].Name}  ·  {currentDevice}" :
            unavailable || !showLive ? "Unsaved · applies when active" :
            previewSuspended ? "Your draft is still here" : "Unsaved · leaving restores saved colours");
        LightNote.ToolTip=LightNote.Text;
        LightDot.Fill=lightError!=null || dirty ? M.Brushes.SandyBrown : showLive && !unavailable ? (M.Brush)Resources["Accent"] : M.Brushes.SlateGray;
        LightPanel.IsEnabled=scene==null;
        KeyboardTools.IsEnabled=scene==null;
    }

    // Only the visible editor can temporarily override the active profile.
    // Leaving it restores the saved version, even when the last write is in flight.
    DeviceLighting? NextWrite()
    {
        if(applied==null || editing<0 || editing>=draft.Length || sessionLocked || disconnected || suspended)return null;
        var preview=CanPreview && editedLights.Contains((draft[editing].Exe,currentDevice)) ? LightDraft(currentDevice) : null;
        foreach(var (model,last) in sentLights)
        {
            if(unavailable.Contains(model))continue;
            var target=preview?.Model==model ? preview : DeviceLighting.Read(applied,model);
            if(uncertain.Contains(model)||!target.Matches(last)) return target;
        }
        if(preview!=null && !unavailable.Contains(preview.Model) && !sentLights.ContainsKey(preview.Model) && !preview.Matches(DeviceLighting.Read(applied,preview.Model)))return preview;
        return null;
    }

    async void WriteLighting()
    {
        if(inspect || !enabled || busy || lightWriting || releasing || quitting || updatingFirmware || scene!=null ||
           applied==null || ghub.IsRunning || !ReferenceEquals(saved.Select(OpenHub.App.Foreground.Current()),applied))return;
        var target=NextWrite();
        if(target==null){ ShowLightingStatus();return; }
        using var cts=new CancellationTokenSource();
        lightCancel=cts;
        lightWriting=true;
        sentLights[target.Model]=target;
        uncertain.Add(target.Model);
        ShowLightingStatus();
        try
        {
            var row=await Task.Run(()=>hardware.PreviewLights(target,cts.Token));
            if(cts.IsCancellationRequested)return;
            if(row.State=="Applied"){uncertain.Remove(target.Model);UpdateKeyboard();}
            else
            {
                lightError=row.State;
                if(row.State=="Disconnected" || row.State.StartsWith("Headset asleep"))unavailable.Add(target.Model);
            }
        }
        catch(OperationCanceledException) when(cts.IsCancellationRequested) { }
        catch(Exception ex){lightError=ex.Message;}
        finally
        {
            lightWriting=false;lightCancel=null;
            ShowLightingStatus();
            if(pending && !quitting && !releasing){pending=false;Refresh(false);}
            else if(!cts.IsCancellationRequested && lightError==null && NextWrite()!=null)lightTimer.Start();
        }
    }

    void CompareLighting(object sender,RoutedEventArgs e)
    {
        previewSuspended=!previewSuspended;
        UpdateKeyboard();
        LightingChanged();
    }

    void RevertLighting(object sender,RoutedEventArgs e)
    {
        var original=Stored;
        if(original==null)return;
        if(currentDevice=="G512")
        {
            var before=look;
            LoadBoard(original);
            if(!before.Same(look))past.Add(before);
            RefreshBoard();
        }
        else
        {
            RememberZones(CurrentZones());
            ReplaceZones(DeviceLighting.Read(original,currentDevice).Zones);
            DrawZones();
        }
        ChangedByUser();
    }

    void KeepLighting(object sender,RoutedEventArgs e)
    {
        if(inspect || !LightingPage || Stored is not {} original || !HasChanges(currentDevice))return;
        try
        {
            savingLight=true;
            var target=LightDraft(currentDevice);
            var next=target.SaveTo(saved,draft[editing]);
            next.Save(Config);
            if(ReferenceEquals(applied,original))
            {
                sentLights.TryAdd(currentDevice,DeviceLighting.Read(original,currentDevice));
                applied=DeviceLighting.Find(next,draft[editing]);
            }
            saved=next;
            editedLights.Remove((draft[editing].Exe,currentDevice));
            previewSuspended=false;
            Status.Text=$"{currentDevice} lighting saved.";
            UpdateKeyboard();
        }
        catch(Exception ex){System.Windows.MessageBox.Show(this,ex.Message,"Could not save lighting");}
        finally{savingLight=false;LightingChanged();}
    }
}
