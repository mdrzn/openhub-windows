using OpenHub.Core;
using System.IO;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using W = System.Windows;
using Media = System.Windows.Media;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly DispatcherTimer catalogTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    readonly CancellationTokenSource catalogCancel = new();
    readonly Dictionary<string,CatalogEntry> catalog = [];
    public event Action<string>? NewListing;
    readonly Dictionary<string,string> depots = [];
    static Dictionary<string,string> ReadDepots()
    {
        Dictionary<string,string> result=[];
        try
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"LGHUB");
            using var current=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"current.json")));
            var build=current.RootElement.GetProperty("buildId").GetString();
            if (!long.TryParse(build,out _)) return result;
            foreach (var (pid,model) in new[]{("c08b","G502"),("c33c","G512"),("0a78","G560"),("0b1f","G733")})
            foreach(var dir in Directory.EnumerateDirectories(Path.Combine(root,"depots",build!),"*_dfu"))
            {
                try
                {
                    using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"dfu.json")));
                    foreach(var part in doc.RootElement.GetProperty("contents").EnumerateArray())
                    {
                        if (part.GetProperty("interfaceInfos").EnumerateArray().Any(i=>
                            string.Equals(i.GetProperty("interfaceId").GetString(),"046d_"+pid,StringComparison.OrdinalIgnoreCase))
                            && Version.TryParse(part.GetProperty("version").GetString(),out var version))
                            result[model]=version.ToString();
                    }
                }
                catch(Exception) { }
            }
        }
        catch(Exception) { }
        return result;
    }
    readonly HashSet<string> failures = [];
    readonly Dictionary<string,string> versions = [];
    static string CatalogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenHub","firmware.json");
    static string WeeklyOff => CatalogPath + ".disabled";
    static string Unread => CatalogPath + ".new";
    public string FirmwareLabel => File.Exists(Unread) ? "Firmware Center  •" : "Firmware Center";
    Window? firmwareWindow;
    StackPanel? cards;
    TextBlock? summary;
    Button? refreshButton;
    bool checking, preparing, updatingFirmware, readingVersions;

    void StartCatalog()
    {
        try
        {
            if (File.Exists(CatalogPath))
            {
                var savedEntries = JsonSerializer.Deserialize<Dictionary<string,CatalogEntry>>(File.ReadAllText(CatalogPath));
                if (savedEntries != null)
                    foreach (var p in FirmwareCatalog.Products)
                        if (savedEntries.TryGetValue(p.Model,out var e) && e!=null) catalog[p.Model]=e;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        FirmwareButton.Content=FirmwareLabel;
        catalogTimer.Tick += async (_,_) =>
        {
            catalogTimer.Interval=TimeSpan.FromHours(6);
            if (!File.Exists(WeeklyOff)) await CheckCatalog(false);
        };
        catalogTimer.Start();
    }

    async Task CheckCatalog(bool force)
    {
        if (checking || preparing || updatingFirmware || quitting || inspect) return;
        var due=FirmwareCatalog.Products.Where(p=>force || FirmwareCatalog.Due(DateTimeOffset.UtcNow,catalog.GetValueOrDefault(p.Model))).ToArray();
        if (due.Length==0) return;
        checking=true;
        try
        {
            DrawFirmware();
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath)!);
            var results=await Task.WhenAll(due.Select(async p =>
            {
                try { return (p.Model,Entry:(CatalogEntry?)await FirmwareCatalog.Check(p,catalogCancel.Token)); }
                catch (Exception) { return (p.Model,Entry:(CatalogEntry?)null); }
            }));
            if (quitting) return;
            List<string> changes=[];
            foreach (var (model,entry) in results)
            {
                if(entry==null) { failures.Add(model); continue; }
                failures.Remove(model);
                if (catalog.TryGetValue(model,out var prev) && entry.Latest is {} next && prev.Latest!=next && firmwareWindow==null)
                    changes.Add(model);
                catalog[model]=entry;
            }
            if (changes.Count>0)
            {
                File.WriteAllText(Unread,"new");
                NewListing?.Invoke(string.Join(", ",changes));
            }
            File.WriteAllText(CatalogPath+".tmp",JsonSerializer.Serialize(catalog));
            File.Move(CatalogPath+".tmp",CatalogPath,true);
            FirmwareButton.Content=FirmwareLabel;
        }
        catch (Exception) { foreach (var p in due) failures.Add(p.Model); }
        finally { checking=false; DrawFirmware(); }
    }

    void FirmwareClick(object sender,RoutedEventArgs e) => OpenFirmware();

    TextBlock Label(string text,bool strong=false,bool accent=false) => new()
    {
        Text=text, Foreground=accent ? (Media.Brush)Resources["Accent"] : strong ? Media.Brushes.White : (Media.Brush)Resources["Hint"],
        FontSize=strong ? 15 : 13, FontWeight=strong ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,2)
    };
    Button ActionButton(string caption,RoutedEventHandler handler)
    {
        var b=new Button { Content=caption,Style=(Style)Resources[typeof(Button)],Margin=new Thickness(6,0,0,0),
            VerticalAlignment=W.VerticalAlignment.Center,Padding=new Thickness(12,8,12,8) };
        b.Click+=handler;
        return b;
    }

    public void OpenFirmware()
    {
        if (inspect || quitting || updatingFirmware) return;
        if (firmwareWindow!=null) { firmwareWindow.WindowState=WindowState.Normal; firmwareWindow.Activate(); return; }
        try { File.Delete(Unread); } catch (Exception) { }
        FirmwareButton.Content=FirmwareLabel;
        var panel=new DockPanel { Margin=new Thickness(22) };
        var win=firmwareWindow=new Window { Title="OpenHub   /   Firmware Center", Width=822,Height=690,
            MinWidth=680,MinHeight=420,Background=Background,Content=panel,FontFamily=FontFamily,FontSize=14,
            WindowStartupLocation=WindowStartupLocation.CenterScreen };
        var head=new DockPanel { Margin=new Thickness(0,0,0,16) };
        DockPanel.SetDock(head,Dock.Top); panel.Children.Add(head);
        refreshButton=ActionButton("Check now",async (_,_)=>await Task.WhenAll(ReadVersions(),CheckCatalog(true)));
        DockPanel.SetDock(refreshButton,Dock.Right); head.Children.Add(refreshButton);
        var title=new StackPanel();
        var caption=Label("Firmware Center",true); caption.FontSize=23;
        title.Children.Add(caption); title.Children.Add(summary=Label("")); head.Children.Add(title);
        var footer=new DockPanel { Margin=new Thickness(0,14,0,0) };
        DockPanel.SetDock(footer,Dock.Bottom); panel.Children.Add(footer);
        var drivers=ActionButton("Device versions",async (_,_)=>{
            if (updatingFirmware) return;
            try { W.MessageBox.Show(await MaintenanceInfo(),"OpenHub · Device versions"); }
            catch(Exception ex){W.MessageBox.Show(ex.Message,"OpenHub");}
        });
        DockPanel.SetDock(drivers,Dock.Right); footer.Children.Add(drivers);
        var weekly=new System.Windows.Controls.CheckBox { Content="Check Logitech weekly",IsChecked=!File.Exists(WeeklyOff),
            VerticalAlignment=W.VerticalAlignment.Center,Foreground=Media.Brushes.White };
        weekly.Click+=async (_,_)=>{
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath)!);
                if(weekly.IsChecked==true) { File.Delete(WeeklyOff); await CheckCatalog(false); }
                else File.WriteAllText(WeeklyOff,"off");
            }
            catch(Exception ex){ weekly.IsChecked=!File.Exists(WeeklyOff); W.MessageBox.Show(ex.Message,"OpenHub"); }
        };
        footer.Children.Add(weekly);
        cards=new StackPanel();
        panel.Children.Add(new ScrollViewer { Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        win.Closed+=(_,_)=>{ firmwareWindow=null; cards=null; summary=null; refreshButton=null; };
        win.Show();
        DrawFirmware();
        _=ReadVersions();
        if(!File.Exists(WeeklyOff)) _=CheckCatalog(false);
    }

    async Task ReadVersions()
    {
        if (readingVersions || updatingFirmware || preparing) return;
        readingVersions=true;
        versions.Clear();
        try
        {
            depots.Clear();
            foreach(var entry in await Task.Run(ReadDepots)) depots[entry.Key]=entry.Value;
            foreach (var line in await Task.Run(()=>hardware.Firmware()))
            {
                var parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length==2) versions[parts[0]]=parts[1];
            }
        }
        catch(Exception) { versions.Clear(); }
        finally { readingVersions=false; DrawFirmware(); }
    }

    void DrawFirmware()
    {
        if (cards==null || summary==null || refreshButton==null) return;
        cards.Children.Clear();
        var last=catalog.Values.OrderBy(e=>e.Checked).Select(e=>e.Checked.ToLocalTime().ToString("dd MMM · HH:mm")).FirstOrDefault();
        refreshButton.IsEnabled=!(checking || preparing || updatingFirmware || readingVersions);
        summary.Text=updatingFirmware ? "Devices released · finish in the Logitech utility" :
            preparing ? "Downloading and verifying Logitech signature…" : checking ? "Checking Logitech support…" :
            failures.Count>0 ? "Some checks failed · cached results may be outdated" :
            last==null ? "No checks yet" : "Logitech Windows downloads   /   "+last;
        foreach (var p in FirmwareCatalog.Products)
        {
            var model=p.Model;
            string local=versions.GetValueOrDefault(model,readingVersions ? "Reading…" : "unavailable");
            var entry=catalog.GetValueOrDefault(model);
            var item=entry?.Latest;
            var compare=item?.Compare(model,local);
            var stale=failures.Contains(model) || FirmwareCatalog.Due(DateTimeOffset.UtcNow,entry);
            var box=new DockPanel();
            var links=new StackPanel { Orientation=W.Controls.Orientation.Horizontal,VerticalAlignment=W.VerticalAlignment.Center };
            DockPanel.SetDock(links,Dock.Right); box.Children.Add(links);
            if (item!=null && item.CanRun(model,local))
            {
                var prepare=ActionButton("Get updater…",async (_,_)=>await LaunchUpdater(model,item));
                prepare.Background=(Media.Brush)Resources["Accent"];
                prepare.Foreground=Media.Brushes.Black; prepare.FontWeight=FontWeights.SemiBold;
                prepare.IsEnabled=refreshButton.IsEnabled && !stale;
                links.Children.Add(prepare);
            }
            var link=ActionButton("Logitech ↗",(_,_)=>{
                try { Process.Start(new ProcessStartInfo($"https://support.logi.com/hc/en-us/articles/{item?.Article ?? p.Support}") {UseShellExecute=true}); }
                catch(Exception ex) { W.MessageBox.Show(ex.Message,"OpenHub"); }
            });
            link.Background=Media.Brushes.Transparent; link.Foreground=(Media.Brush)Resources["Accent"];
            links.Children.Add(link);
            var image=new W.Controls.Image { Source=art.GetValueOrDefault(model),Width=55,Height=58,Margin=new Thickness(0,0,16,0) };
            box.Children.Add(image);
            var lines=new StackPanel{Margin=new Thickness(0,0,10,0)};
            lines.Children.Add(Label((model=="G502" ? "G502 HERO" : model)+"    ·    "+(model=="C920" ? "USB webcam" : local),true));
            string state=entry==null ? "No catalog data" : item==null ?
                (model=="C920" ? "No standalone updater listed" : "No standalone updater listed · check G HUB") :
                compare<0 ? "Older firmware · downgrade blocked" : compare==0 ? "Installed version matches" :
                compare>0 ? "New firmware listed" : model=="G560" && item.Url==Package.SpeakerUrl ?
                "Bluetooth utility · target version unknown" : "Utility listed · verify applicability";
            if (depots.TryGetValue(model,out var bundled))
                state+="   /   G HUB local "+bundled;
            lines.Children.Add(Label((failures.Contains(model) ? "Check failed · " : stale && entry!=null ? "Cached · " : "")+state,false,!stale && compare>0));
            if(item!=null)
            {
                var note=Label($"{item.Version}    /    {item.Date:dd MMM yyyy}    ·    {item.Notes}");
                note.MaxHeight=39; note.TextTrimming=TextTrimming.CharacterEllipsis;
                note.ToolTip=item.Notes;
                lines.Children.Add(note);
            }
            box.Children.Add(lines);
            cards.Children.Add(new Border { Background=(Media.Brush)Resources["Inactive"],CornerRadius=new CornerRadius(10),
                Padding=new Thickness(15,10,15,10),Margin=new Thickness(0,0,4,8),Child=box });
        }
    }

    async Task LaunchUpdater(string model,Package item)
    {
        if (preparing || checking || updatingFirmware || quitting || firmwareWindow==null) return;
        if (busy || releasing || listening!=null || ghub.IsRunning)
        {
            W.MessageBox.Show("Devices busy. Wait for refresh or close G HUB and any tests first.","Firmware Center");
            return;
        }
        var owner=firmwareWindow;
        preparing=true;
        DrawFirmware();
        string? exe=null;
        try
        {
            exe=await Task.Run(()=>VerifiedUpdater.Prepare(model,item,catalogCancel.Token));
            if (owner!=firmwareWindow || quitting) return;
            var warning=model=="G560" ? "This utility is for Bluetooth. Its version cannot be compared to the speaker firmware." :
                "Updating this mouse can erase all onboard profiles.";
            if (W.MessageBox.Show(owner,$"Logitech Inc · Verified {model} utility {item.Version}\n\n{warning}\n\nRelease devices and open the updater? Keep power and USB connected. OpenHub will stay in preview afterwards.",
                "Firmware Center",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            if (quitting || busy || releasing || listening!=null || sessionLocked || disconnected || suspended || ghub.IsRunning)
                throw new InvalidOperationException("Devices busy. Try again after closing G HUB and any tests.");
            updatingFirmware=true;
            resumeLive=resumeKeys=false;
            DrawFirmware();
            if(CanRelease) await Release();
            if(CanRelease || armed || busy || quitting || ghub.IsRunning) throw new InvalidOperationException("Could not release devices.");
            var installed=await Task.Run(()=>hardware.Firmware());
            var target=installed.Single(v=>v.StartsWith(model+" ",StringComparison.Ordinal)).Split(' ',StringSplitOptions.RemoveEmptyEntries).Last();
            if(!item.CanRun(model,target)) throw new InvalidOperationException("Recheck device and firmware version.");
            using var file=new FileStream(exe,FileMode.Open,FileAccess.Read,FileShare.Read);
            await Task.Run(()=>VerifiedUpdater.Validate(exe));
            if (ghub.IsRunning || quitting || sessionLocked || disconnected || suspended || firmwareWindow!=owner) return;
            using var process=Process.Start(new ProcessStartInfo(exe){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(exe)!})
                ?? throw new IOException("Updater could not start.");
            await process.WaitForExitAsync();
        }
        catch(Exception ex) { if(!quitting) W.MessageBox.Show(ex.Message,"Firmware Center"); }
        finally
        {
            if(exe!=null)
            {
                var folder=Path.GetDirectoryName(exe)!;
                if(model=="G560") folder=Path.GetDirectoryName(folder)!;
                try { if(Path.GetFileName(folder).StartsWith("OpenHub-",StringComparison.Ordinal)) Directory.Delete(folder,true); }
                catch(Exception) { }
            }
            preparing=false;
            updatingFirmware=false;
            if(!quitting) { UpdateMode(); DrawFirmware(); await ReadVersions(); }
        }
    }
}
