using Panel=System.Windows.Controls.Panel;
using System.Windows;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using M=System.Windows.Media;
using VerticalAlignment=System.Windows.VerticalAlignment;
using Orientation=System.Windows.Controls.Orientation;

namespace OpenHub.App;

public partial class MainWindow
{
    Action? studioReturn;
    Action? studioRefresh;

    Action? stopVideo;
    void CloseStudio()
    {
        supportSession?.Cancel();supportSession?.Dispose();supportSession=null;
        stopVideo?.Invoke();stopVideo=null;
        Studio.Visibility=Visibility.Collapsed;
        StudioBody.Children.Clear();StudioFooter.Children.Clear();StudioTabs.Children.Clear();
        studioRefresh=null;studioReturn=null;
        SyncButton.Foreground=(M.Brush)Resources["Hint"];
        HomeTab.Foreground=(M.Brush)Resources["Accent"];
    }
    void ReturnStudio(object sender,RoutedEventArgs args)
    {
        var restore=studioReturn;
        CloseStudio();
        if(restore!=null)restore();else HomeClick(sender,args);
    }
    void StartStudio(string title,bool sync=false)
    {
        var origin=hero;
        var id=currentDevice;
        var editingPage=Workspace.IsVisible;
        var tab=ShortcutPanel.IsVisible?ShortcutPage:LightPanel.IsVisible && id=="G502"?LightPage:MousePage;
        var previous=studioReturn;
        CloseStudio();
        studioReturn=previous??(()=>{
            if(editingPage && nav.TryGetValue(id,out var device)){
                Navigate(device,new RoutedEventArgs());
                if(id is "G502" or "G512")Page(tab,new RoutedEventArgs());
            }
            else if(editingPage && id=="profiles")Navigate(Manage,new RoutedEventArgs());
            else Browse(origin);
        });
        listening?.Cancel();
        hero=null;
        Gallery.Visibility=Showcase.Visibility=Workspace.Visibility=EditorFooter.Visibility=Visibility.Collapsed;
        KeyboardTools.Visibility=LightPanel.Visibility=Visibility.Collapsed;
        StudioTitle.Text=title;Studio.Visibility=Visibility.Visible;StudioScroll.ScrollToTop();
        if(sync){HomeTab.Foreground=(M.Brush)Resources["Hint"];SyncButton.Foreground=(M.Brush)Resources["Accent"];}
        UpdateKeyboard();LightingChanged();
    }
    TextBlock CopyText(string text,int size=14,bool bright=false)=>new(){
        Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,VerticalAlignment=VerticalAlignment.Center,
        Foreground=bright?M.Brushes.White:(M.Brush)Resources["Hint"],
        FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal};
    Button CommandButton(string title,Action action,bool primary=false)
    {
        var button=new Button{Content=title,Margin=new Thickness(0,0,7,0),FontWeight=FontWeights.SemiBold};
        if(primary){button.Background=(M.Brush)Resources["Accent"];button.Foreground=Swatch("#0B2020");}
        button.Click+=(_,_)=>action();return button;
    }
    StackPanel Card(Panel parent,string title,int column=0)
    {
        var body=new StackPanel();
        var box=new Border{Child=body,Padding=new Thickness(20,17,20,17),CornerRadius=new CornerRadius(15),
            Margin=new Thickness(column==0?0:6,0,column==0 && parent is Grid?6:0,12),Background=Swatch("#171A1F")};
        Grid.SetColumn(box,column);parent.Children.Add(box);
        var label=CopyText(title,18,true);label.Margin=new Thickness(0,0,0,14);body.Children.Add(label);
        return body;
    }
    Grid Columns(double left=1,double right=1)
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=new(left,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new(right,GridUnitType.Star)});
        StudioBody.Children.Add(grid);return grid;
    }
    Slider Level(Panel panel,string title,int min,int max,int value,string unit)
    {
        var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
        var display=CopyText(value+unit,15,true);DockPanel.SetDock(display,Dock.Right);
        line.Children.Add(display);line.Children.Add(CopyText(title));
        var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,Value=value,Margin=new Thickness(0,0,0,9)};
        slider.ValueChanged+=(_,_)=>display.Text=(int)slider.Value+unit;
        System.Windows.Automation.AutomationProperties.SetName(slider,title);
        panel.Children.Add(line);panel.Children.Add(slider);return slider;
    }
    void Banner(string id,string title,string hint,string colour)
    {
        var row=new DockPanel();
        row.Children.Add(new System.Windows.Controls.Image{Source=photos[id].Source,Width=155,Height=105,Margin=new Thickness(0,0,24,0)});
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(CopyText(title,22,true));text.Children.Add(CopyText(hint));
        row.Children.Add(text);
        var bg=new M.RadialGradientBrush(Swatch(colour).Color,Swatch("#15191F").Color){Center=new(.10,.55),GradientOrigin=new(.10,.55),RadiusX=.4,RadiusY=1.6};
        StudioBody.Children.Add(new Border{Background=bg,Child=row,Padding=new Thickness(20,6,20,6),CornerRadius=new CornerRadius(16),Margin=new Thickness(0,0,0,14)});
    }
}
