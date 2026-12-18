using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using OpenHub.Core.Profiles;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly Dictionary<string, Button> nav = [];
    readonly Dictionary<string, TextBlock> details = [];
    readonly Dictionary<string, BitmapSource?> art = [];
    string currentDevice = "G502";
    static Visibility ShowIf(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    static Catalog ImportSelected()
    {
        var catalog = GHubDatabase.Read();
        var file = Path.Combine(Folder, "import-apps.txt");
        return File.Exists(file) ? catalog.FilterApplications(File.ReadAllLines(file)) : catalog;
    }

    static BitmapSource? Artwork(string id, string file)
    {
        try
        {
            var custom = Path.Combine(Folder, "Artwork", id + ".png");
            if (File.Exists(custom)) return ReadPicture(custom);
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "LGHUB", "depots");
            if (!Directory.Exists(root)) return null;
            foreach (var dir in Directory.GetDirectories(root).OrderByDescending(Directory.GetLastWriteTimeUtc))
            {
                string path = Path.Combine(dir, file);
                if (!File.Exists(path)) continue;
                return ReadPicture(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException) { }
        return null;
    }

    static BitmapSource? ReadPicture(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 16000000) return null;
        var source = new BitmapImage();
        source.BeginInit();
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.DecodePixelWidth = Path.GetFileName(path) is "G512.png" or "front_ext3.png" ? 2400 : 980;
        source.StreamSource = stream;
        source.EndInit();
        source.Freeze();
        return source;
    }

    readonly Dictionary<string,System.Windows.Shapes.Ellipse> draftMarks=[];
    void CreateNavigation()
    {
        void Device(string id, string name, string path, string glyph)
        {
            var picture = art[id] = (id=="G502"?Artwork("front_hero", "g502_hero/front_hero.png"):null)??Artwork(id,path);
            var row = new DockPanel { Height = 75 };
            var icon = new Border { Width = 62, Height = 62, Margin = new Thickness(0, 0, 10, 0) };
            icon.Child = picture != null ? new Image { Source = picture, Stretch = System.Windows.Media.Stretch.Uniform } :
                new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 22, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if(icon.Child is Image pic) thumbnails[id]=pic;
            row.Children.Add(icon);
            var mark=draftMarks[id]=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=Brushes.SandyBrown,Visibility=Visibility.Collapsed,ToolTip="Unsaved lighting"};
            DockPanel.SetDock(mark,Dock.Right);
            row.Children.Add(mark);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold });
            var info = details[id] = new TextBlock { Text = id == "C920" ? "Camera" : "Checking…", Foreground = (Brush)Resources["Hint"], FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            var subtitle=dockText[id]=new TextBlock{Foreground=(Brush)Resources["Hint"],FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis};
            text.Children.Add(subtitle);
            row.Children.Add(text);
            var item = nav[id] = new Button { Tag = id, Content = row, Style=(Style)Resources["DockItem"], ToolTip = name };
            System.Windows.Automation.AutomationProperties.SetName(item, name);
            item.Click += (_,_)=>ShowDevice(id);
            Devices.Children.Add(item);
        }
        Device("G502", "G502 HERO", "core_assets/thumbnails/g502_hero.png", "\uE962");
        Device("G512", "G512", "g513_italian/front_ext3.png", "\uE765");
        Device("G560", "G560", "g560/front.png", "\uE767");
        Device("G733", "G733", "g733_0b1f/front_black.png", "\uE7F6");
        Device("C920", "C920", "c920/front.webp", "\uE722");
    }

    void FilterLighting()
    {
        Warnings.Visibility = ShowIf(Warnings.Text.Length > 0 && currentDevice is "G502" or "profiles");
    }

    void Navigate(object sender, RoutedEventArgs args)
    {
        CloseStudio();
        hero=null;
        Gallery.Visibility=Showcase.Visibility=Visibility.Collapsed;
        Workspace.Visibility=EditorFooter.Visibility=Visibility.Visible;
        OptionsBar.Visibility=ShowIf(inspect || !enabled);
        currentDevice = (string?)((Button)sender).Tag ?? "profiles";
        bool manage = sender == Manage;
        foreach (var item in nav.Values.Append(Manage))
        {
            item.Background = item == sender ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(28, 57, 51)) : Brushes.Transparent;
            item.Foreground = item == sender ? (Brush)Resources["Accent"] : Brushes.White;
        }
        Management.Visibility = ShowIf(manage);
        Tabs.Visibility = ShowIf(currentDevice is "G502" or "G512" or "G560" or "G733");
        AudioPage.Visibility=ShowIf(currentDevice=="G560");
        MousePage.Visibility=ShortcutPage.Visibility=ShowIf(currentDevice is "G502" or "G512");
        LightPage.Visibility = ShowIf(currentDevice is "G502" or "G560" or "G733");
        FilterLighting();
        if (manage)
        {
            listening?.Cancel();
            Heading.Text = "Profiles";
            VolumeTools.Visibility = KeyboardTools.Visibility = MousePanel.Visibility = Product.Visibility = LightPanel.Visibility = ShortcutPanel.Visibility = Visibility.Collapsed;
            Workspace.ScrollToTop(); LightingChanged();
            return;
        }
        (Heading.Text, ProductTitle.Text, ProductHelp.Text) = currentDevice switch
        {
            "G512" => ("Keyboard", "G512", "Set one effect for the keyboard or paint individual keys. Per-key colours take priority."),
            "G560" => ("Speakers", "G560", "Choose a zone or apply one effect to both speakers. Sound controls are on the Sound tab."),
            "G733" => ("Headset", "G733", "Audio controls apply across profiles."),
            "C920" => ("Webcam", "C920 HD Pro", "Open camera controls to check the available focus, exposure, zoom and colour settings. Choose Preview for live video."),
            _ => ("Mouse", "G502 HERO", "Select DPI lights or Logo to edit one zone. All zones changes both.")
        };
        ProductState.Text = currentDevice == "C920" ? "Manual controls" : details[currentDevice].Text;
        Art.Height = currentDevice == "C920" ? 150 : 108;
        Art.Source = art[currentDevice];
        Art.Visibility = ShowIf(Art.Source != null && currentDevice != "G512");
        KeyView.Visibility=ShowIf(currentDevice=="G512");
        UpdateKeyboard();
        Actions.Visibility = ShowIf(currentDevice is "G733" or "C920");
        Headset.Visibility = Mic.Visibility = ShowIf(currentDevice == "G733");
        Camera.Visibility = ShowIf(currentDevice == "C920");
        RefreshAudioTools();
        Page(currentDevice is "G560" or "G733"?LightPage:MousePage, args);
    }
}
