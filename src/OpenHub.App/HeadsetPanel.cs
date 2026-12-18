using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using OpenHub.Hid;

namespace OpenHub.App;

public partial class MainWindow
{
    async void HeadsetClick(object sender, RoutedEventArgs e)
    {
        Headset.IsEnabled = false;
        try
        {
            var start = await Task.Run(() => HeadsetControls.Open());
            if(currentDevice!="G733" || !Workspace.IsVisible)return;
            StartStudio("Headset controls");
            Banner("G733","G733","These settings apply across profiles.","#253249");
            var root=Card(StudioBody,"Power & sidetone");
            TextBox Field(string text, int initial)
            {
                root.Children.Add(new TextBlock { Text = text, Margin = new Thickness(0, 14, 0, 6) });
                var box = new TextBox { Text = initial.ToString(), MaxLength = 3 };
                root.Children.Add(box);
                return box;
            }
            var idle = Field("Power off after inactivity · minutes (0 = never)", start.Minutes);
            var side = Field("Sidetone · 0–100", start.Sidetone);
            var info = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 14, 0, 14),
                Text = ghub.IsRunning ? "Read only while G HUB is running." : "Device-wide settings. Sidetone may be inaudible on some firmware."
            };
            root.Children.Add(info);
            var apply = new Button { Content = "Apply and verify", IsEnabled = !ghub.IsRunning };
            apply.Click += async (_, _) =>
            {
                apply.IsEnabled = false;
                try
                {
                    if (!int.TryParse(idle.Text, out int minutes) || !int.TryParse(side.Text, out int level)) throw new InvalidOperationException("Enter whole numbers.");
                    var result = await Task.Run(() => HeadsetControls.Open(new(minutes, level)));
                    info.Text = $"Device readback · {result.Minutes} min · sidetone {result.Sidetone}";
                }
                catch (Exception ex) { info.Text = ex.Message; }
                finally { apply.IsEnabled = !ghub.IsRunning; }
            };
            root.Children.Add(apply);
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { Headset.IsEnabled = true; }
    }
}
