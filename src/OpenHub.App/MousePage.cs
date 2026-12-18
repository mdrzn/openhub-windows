using Rectangle = System.Windows.Shapes.Rectangle;
using VerticalAlignment = System.Windows.VerticalAlignment;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Brushes = System.Windows.Media.Brushes;
using Brush = System.Windows.Media.Brush;
using MouseButtons = OpenHub.Core.Features.MouseButtons;
using OpenHub.Core.Profiles;

namespace OpenHub.App;

public partial class MainWindow
{
    readonly Dictionary<int, (Rectangle Dot, TextBlock Text)> markers = [];
    // Optional local artwork. Only use the matching wired HERO revision and aspect ratios.
    static System.Windows.Media.Imaging.BitmapSource? ReadView(string path, int width)
    {
        using var stream = System.IO.File.OpenRead(path);
        if (stream.Length > 8 * 1024 * 1024) return null;
        var source = new System.Windows.Media.Imaging.BitmapImage();
        source.BeginInit();
        source.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        source.DecodePixelHeight = 900;
        source.StreamSource = stream;
        source.EndInit();
        source.Freeze();
        return Math.Abs(source.PixelWidth * 3 - width) <= 3 ? source : null;
    }

    bool TryLocalViews()
    {
        var root = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "LGHUB", "depots");
        try
        {
            IEnumerable<string> Folders()
            {
                yield return System.IO.Path.Combine(Folder, "Artwork");
                if (!System.IO.Directory.Exists(root)) yield break;
                foreach (var dir in System.IO.Directory.GetDirectories(root).OrderByDescending(System.IO.Directory.GetLastWriteTimeUtc))
                    yield return System.IO.Path.Combine(dir, "g502_hero", "images", "device");
            }
            foreach (var folder in Folders())
            {
                var top = System.IO.Path.Combine(folder, "front_hero.png");
                var side = System.IO.Path.Combine(folder, "side_hero.png");
                if (!System.IO.File.Exists(top) || !System.IO.File.Exists(side)) continue;
                var frontView = ReadView(top, 1391);
                var sideView = ReadView(side, 936);
                if (frontView == null || sideView == null) continue;
                MapCanvas.Children.Clear();
                MapCanvas.Width = 430;
                void View(System.Windows.Media.Imaging.BitmapSource source, int x)
                {
                    var image = new System.Windows.Controls.Image { Source = x == 46 ? MousePhoto(source) : source, Height = 270 };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    Canvas.SetLeft(image, x);
                    Canvas.SetTop(image, 6);
                    MapCanvas.Children.Add(image);
                }
                View(frontView, 46);
                View(sideView, 267);
                return true;
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException) { }
        return false;
    }

    void DrawMap()
    {
        bool photos = TryLocalViews();
        void Mark(int bit, string name, int x, int y, int top, bool right = false)
        {
            var muted = (Brush)Resources["Hint"];
            void Place(UIElement item, double left, double t)
            {
                Canvas.SetLeft(item, left);
                Canvas.SetTop(item, t);
                MapCanvas.Children.Add(item);
            }
            int end = photos ? (right ? (x > 260 ? 374 : 194) : 39) : (right ? 306 : 74);
            int kink = end + (right ? -9 : 9);
            Place(new Polyline
            {
                Stroke = Brushes.SlateGray,
                Points = new() {
                new(x,y),new(kink,top),new(end,top) }
            }, 0, 0);
            var marker = new Rectangle { Width = 12, Height = 12, RadiusX = 4, RadiusY = 4, Fill = Brushes.SlateGray, Stroke = Brushes.White };
            Place(marker, x - 6, y - 6);
            var label = new TextBlock
            {
                Text = name,
                FontWeight = FontWeights.SemiBold,
                FontSize = 14,
                Foreground = muted,
                Width = 70,
                TextAlignment = right ? TextAlignment.Left : TextAlignment.Right
            };
            foreach(var element in new FrameworkElement[]{marker,label})
            {
                element.Cursor=System.Windows.Input.Cursors.Hand;
                element.ToolTip=$"Edit {name} shortcut";
                element.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;OpenShortcut(bit);};
            }
            Place(label, right ? end + 5 : end - 75, top - 10);
            markers[bit] = (marker, label);
        }
        if (photos)
        {
            Mark(7, "G8", 75, 79, 49);
            Mark(6, "G7", 72, 114, 139);
            Mark(10, "Tilt L", 109, 93, 93);
            Mark(9, "Tilt R", 144, 93, 93, true);
            Mark(8, "G9", 127, 146, 162, true);
            Mark(5, "G6", 295, 126, 104, true);
            Mark(4, "G5", 318, 146, 156, true);
            Mark(3, "G4", 324, 187, 208, true);
            return;
        }
        Mark(7, "G8", 139, 58, 32);
        Mark(6, "G7", 131, 97, 124);
        Mark(10, "Tilt left", 170, 82, 79);
        Mark(4, "G5", 119, 138, 160);
        Mark(3, "G4", 113, 174, 197);
        Mark(5, "G6", 109, 214, 238);
        Mark(9, "Tilt right", 204, 82, 65, true);
        Mark(8, "G9", 187, 132, 147, true);
    }

    void Highlight(int bit, bool down)
    {
        foreach (var (key, pair) in markers)
        {
            pair.Text.Foreground = (Brush)Resources[key == bit ? "Accent" : "Hint"];
            pair.Dot.Fill = key == bit ? (Brush)Resources["Accent"] : Brushes.SlateGray;
        }
        LastButton.Text = $"{MouseButtons.Label($"G502 bit {bit}")}   ·   {(down ? "Pressed" : "Released")}";
    }

    void MouseSummary(Profile profile)
    {
        MouseActions.Children.Clear();
        foreach (var (bit, title) in new[] { (5, "G6   /   Thumb"), (6, "G7   /   Rear"), (7, "G8   /   Front"), (8, "G9   /   Centre") })
        {
            var binding = bindings.Items.FirstOrDefault(b => b.Trigger == $"G502 bit {bit}");
            var suggestion = bit is 6 or 7 ? null : profile.Suggestions.FirstOrDefault(s => s.Label == (bit == 5 ? "G6" : "G9"));
            var action = binding?.Sequence ?? suggestion?.Sequence;
            string detail = action switch
            {
                "PlayPause" => "Media play / pause",
                null => "No OpenHub shortcut",
                _ when action.StartsWith("CycleDpi ") => "DPI   " + action[9..].Replace(" ", "  →  "),
                _ => OpenHub.Core.Input.ShortcutAction.Describe(action)
            };
            var row = new DockPanel { Margin = new Thickness(3, 4, 0, 4) };
            var edit = new System.Windows.Controls.Button { Content = binding != null ? "Edit" : suggestion != null ? "Review" : "Assign", Width = 90, Padding = new Thickness(8, 5, 8, 5) };
            edit.Click += (_, _) => OpenShortcut(bit);
            DockPanel.SetDock(edit, Dock.Right);
            row.Children.Add(edit);
            row.Children.Add(new TextBlock { Text = title, Width = 128, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = (binding == null && suggestion != null ? "Suggested   ·   " : "") + detail, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = detail, VerticalAlignment = VerticalAlignment.Center, Foreground = (Brush)Resources["Hint"] });
            AssignmentMenu(row,$"G502 bit {bit}");
            MouseActions.Children.Add(row);
        }
    }
}
