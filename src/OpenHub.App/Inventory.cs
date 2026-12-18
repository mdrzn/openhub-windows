using OpenHub.Core;
using System.Windows;
using System.Windows.Controls;

namespace OpenHub.App;

public partial class MainWindow
{
    void OfflineClick(object sender, RoutedEventArgs e) => LayoutDevices();

    void UpdateInventory(int[] products, bool camera)
    {
        connected = DeviceCatalog.All.Where(d => d.ProductId == DeviceCatalog.C920 ? camera : products.Contains(d.ProductId))
            .Select(d => d.Model).ToHashSet();
        unknownCount = products.Count(pid => DeviceCatalog.Find(pid)==null);
        LayoutDevices();
    }

    void LayoutDevices()
    {
        // Keep a disconnected editor accessible until the user returns home.
        visibleModels = order.Where(id => Offline.IsChecked==true || connected?.Contains(id)==true || hero==id).ToArray();
        int count=visibleModels.Length;
        Inventory.Text=connected==null ? "Checking devices…" : $"{connected.Count} supported models connected" +
            (unknownCount>0 ? $"   ·   {unknownCount} unverified HID product IDs" : "");
        EmptyGallery.Text=connected==null ? "Looking for devices…" : unknownCount>0 ?
            "Unverified hardware found. Open Device support to run read-only checks." :
            "No supported devices found. Connect a device or show offline models.";
        EmptyGallery.Visibility=ShowIf(count==0);
        Devices.Columns=Math.Max(1,count);
        PreviousDevice.Visibility=NextDevice.Visibility=ShowIf(count>1);
        foreach(var id in order)
            deviceCards[id].Visibility=nav[id].Visibility=ShowIf(visibleModels.Contains(id));

        int columns=count==4 ? 2 : Math.Clamp(count,1,3);
        int rows=Math.Max(1,(count+columns-1)/columns);
        CardGrid.ColumnDefinitions.Clear();
        CardGrid.RowDefinitions.Clear();
        for(int i=0;i<columns;i++) CardGrid.ColumnDefinitions.Add(new());
        for(int i=0;i<rows;i++) CardGrid.RowDefinitions.Add(new(){Height=new GridLength(i==0 && count==5?1.15:1,GridUnitType.Star)});
        int gap=rows*columns-count;
        for(int i=0;i<count;i++)
        {
            var card=deviceCards[visibleModels[i]];
            int slot=i>=columns-gap ? i+gap : i;
            Grid.SetRow(card,slot/columns);
            Grid.SetColumn(card,slot%columns);
            Grid.SetColumnSpan(card,i==columns-gap-1 ? 1+gap : 1);
        }
    }
}
