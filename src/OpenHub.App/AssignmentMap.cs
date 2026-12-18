using Binding=OpenHub.Core.Input.Binding;
using OpenHub.Core.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using Button=System.Windows.Controls.Button;
using Image=System.Windows.Controls.Image;
using MouseButtons=OpenHub.Core.Features.MouseButtons;
using DragDropEffects=System.Windows.DragDropEffects;
using Brush=System.Windows.Media.Brush;

namespace OpenHub.App;

public partial class MainWindow
{
    void AssignmentMenu(FrameworkElement target,string trigger)
    {
        target.ContextMenu=null;
        if(bindings.Find(trigger) is not {} binding)return;

        string key=MouseButtons.Label(trigger).Split(" · ")[0];
        var menu=new System.Windows.Controls.ContextMenu
        {
            Background=Swatch("#1B2128"),BorderBrush=Swatch("#3D4954"),Padding=new Thickness(4)
        };
        var remove=new System.Windows.Controls.MenuItem
        {
            Header=$"Remove {key} assignment",
            Style=(Style)Resources["RemoveShortcutItem"],
            ToolTip=ShortcutAction.Describe(binding.Sequence)
        };
        // The context target may differ from the selected button.
        remove.Click+=(_,_)=>{
            if(!ReferenceEquals(bindings.Find(trigger),binding))return;
            Assign(trigger,null);
            if(MousePanel.IsVisible && editing>=0)MouseSummary(draft[editing]);
        };
        menu.Items.Add(remove);
        target.ContextMenu=menu;
    }

    void DrawAssignments()
    {
        AssignmentMap.Children.Clear();
        void Place(FrameworkElement element,double x,double y)
        {
            Canvas.SetLeft(element,x);Canvas.SetTop(element,y);
            AssignmentMap.Children.Add(element);
        }
        void Target(string trigger,double x,double y,double width,bool marker=false)
        {
            bool selected=trigger==selectedTrigger;
            string name=MouseButtons.Label(trigger).Split(" · ")[0];
            string action=bindings.Find(trigger) is {} binding ? ShortcutAction.Describe(binding.Sequence) : "Assign +";
            var button=CommandButton("",()=>SelectTarget(trigger));
            button.Width=width;
            button.Height=marker?width:46;
            button.Padding=new Thickness(0);
            button.Margin=new Thickness(0);
            button.ToolTip=MouseButtons.Label(trigger)+"   ·   "+action;
            System.Windows.Automation.AutomationProperties.SetName(button,marker?"Select "+name:name+" · "+action);
            Brush idle=Swatch(selected?(marker?"#62EBCC":"#153A35"):marker?"#8999A9":"#242D35");
            button.Background=idle;
            if(!marker)
            {
                var line=new DockPanel{Width=width-18};
                var key=CopyText(name,14,true);
                key.Foreground=(Brush)Resources["Accent"];key.FontWeight=FontWeights.Bold;
                key.Margin=new Thickness(0,0,9,0);
                line.Children.Add(key);
                string brief=action.StartsWith("Cycle DPI")?"Cycle DPI":action;
                if(name.StartsWith("Tilt"))key.Text=name=="Tilt right"?"Tilt R":"Tilt L";
                var text=CopyText(brief,14,true);
                text.TextWrapping=TextWrapping.NoWrap;
                text.TextTrimming=TextTrimming.CharacterEllipsis;
                line.Children.Add(text);
                button.Content=line;
            }
            AssignmentMenu(button,trigger);
            button.AllowDrop=true;
            button.DragOver+=(_,e)=>{
                e.Handled=true;
                e.Effects=draggedCommand==null?DragDropEffects.None:DragDropEffects.Copy;
                if(draggedCommand!=null)button.Background=Swatch("#247769");
            };
            button.DragLeave+=(_,_)=>button.Background=idle;
            button.Drop+=(_,e)=>{
                e.Handled=true;
                button.Background=idle;
                if(draggedCommand==null)return;
                e.Effects=DragDropEffects.Copy;
                Assign(trigger,draggedCommand,draggedMode??(trigger==selectedTrigger?selectedMode:null));
            };
            Place(button,x,y);
        }
        var pictures=MapCanvas.Children.OfType<Image>().ToArray();
        bool keyboard=currentDevice=="G512";
        if(keyboard || pictures.Length!=2)
        {
            var triggers=Binding.Triggers.Where(t=>t.StartsWith('F')==keyboard).ToArray();
            for(int i=0;i<triggers.Length;i++)
                Target(triggers[i],15+i%2*365,35+i/2*58,345);
            return;
        }
        for(int i=0;i<2;i++)
        {
            var photo=new Image{Source=pictures[i].Source,Height=369,IsHitTestVisible=false};
            Place(photo,i==0?186:447,20);
        }
        void Pin(int bit,int x,int y,int left,int top,int width=165)
        {
            string trigger=$"G502 bit {bit}";
            bool selected=selectedTrigger==trigger;
            int edge=left<x ? left+width : left;
            Place(new Polyline{
                Points=new(){new(x,y),new(edge+(left<x?16:-16),top),new(edge,top)},
                Stroke=(Brush)Resources[selected?"Accent":"Hint"],StrokeThickness=selected?2:1,IsHitTestVisible=false
            },0,0);
            Target(trigger,left,top-23,width);
            Target(trigger,x-10,y-10,20,true);
        }
        Pin(7,226,120,7,64);
        Pin(10,272,139,7,132);
        Pin(6,222,168,7,200);
        Pin(8,297,212,7,338);
        Pin(9,320,139,351,62,132);
        Pin(5,485,185,568,93);
        Pin(4,517,212,568,216);
        Pin(3,525,268,568,331);
    }
}
