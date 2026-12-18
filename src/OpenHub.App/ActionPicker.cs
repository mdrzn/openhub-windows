using OpenHub.Core.Input;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using CheckBox=System.Windows.Controls.Primitives.ToggleButton;
using Binding=OpenHub.Core.Input.Binding;
using MouseButtons=OpenHub.Core.Features.MouseButtons;
using Point=System.Windows.Point;
using DragDropEffects=System.Windows.DragDropEffects;
using Brush=System.Windows.Media.Brush;

namespace OpenHub.App;

public partial class MainWindow
{
    string selectedTrigger="G502 bit 6";
    string actionGroup="Navigation";
    readonly List<CheckBox> modifierBoxes=[];
    bool paintingAssignment;
    string? draggedCommand;
    string selectedMode => Playback.SelectedItem as string ?? "Once";

    void InitPicker()
    {
        void Resize()=>ShortcutPanel.Height=Math.Clamp(Workspace.ActualHeight-96,480,850);
        Workspace.SizeChanged+=(_,_)=>Resize();
        Resize();
        Playback.ItemsSource=Binding.Modes;
        Playback.SelectionChanged+=(_,_)=>{
            if(!paintingAssignment && bindings.Find(selectedTrigger) is {} item)
                Assign(selectedTrigger,item.Sequence,selectedMode);
        };
        ActionSearch.TextChanged+=(_,_)=>{
            SearchHint.Visibility=ShowIf(ActionSearch.Text.Length==0);
            RenderChoices();
        };
        ActionSearch.KeyDown+=(_,e)=>{if(e.Key==Key.Escape){ActionSearch.Clear();e.Handled=true;}};
        ActionCode.TextChanged+=(_,_)=>PreviewCommand();
        MacroMode.Checked+=(_,_)=>{
            MacroEditor.Visibility=Visibility.Visible;
            ActionCode.Text=bindings.Find(selectedTrigger)?.Sequence??"";
            RenderChoices();
            PreviewCommand();
        };
        MacroMode.Unchecked+=(_,_)=>{MacroEditor.Visibility=Visibility.Collapsed;RenderChoices();};
        foreach(string name in new[]{"Ctrl","Shift","Alt","Win"})
        {
            var box=new CheckBox{Content=name,Style=(Style)Resources["ModifierChip"]};
            modifierBoxes.Add(box);
            ModifiersRow.Children.Add(box);
        }
    }

    void ShowAssignmentMap()
    {
        bool keyboard=currentDevice=="G512";
        if(keyboard!=selectedTrigger.StartsWith('F'))selectedTrigger=keyboard?"F1":"G502 bit 6";
        MapTitle.Text=keyboard?"G512   /   Function keys":"G502 HERO";
        ShortcutHint.Text=keyboard?"F1–F11 reserve Windows hotkeys on all keyboards.":
            "G502 buttons can still perform their original action. Save profiles to apply changes.";
        MacroMode.IsChecked=false;
        ActionSearch.Clear();
        foreach(var box in modifierBoxes)box.IsChecked=false;
        RenderChoices();
        RefreshAssignment();
    }

    void RefreshAssignment()
    {
        var current=bindings.Find(selectedTrigger);
        var name=MouseButtons.Label(selectedTrigger);
        SelectedAssignment.ToolTip=SelectedAssignment.Text=name+"    ·    "+(current==null?"Unassigned":ShortcutAction.Describe(current.Sequence));
        paintingAssignment=true;
        Playback.SelectedItem=current?.Mode??"Once";
        paintingAssignment=false;
        UndoAssignment.IsEnabled=bindings.CanUndo;
        RemoveAssignment.Visibility=ShowIf(current!=null);
        RemoveAssignment.Content=$"Remove {name.Split(" · ")[0]} assignment";
        AssignmentMenu(SelectedAssignment,selectedTrigger);
        DrawAssignments();
        if(MacroMode.IsChecked==true)PreviewCommand();
    }

    void SelectTarget(string trigger)
    {
        if(trigger==selectedTrigger)return;
        selectedTrigger=trigger;
        MacroMode.IsChecked=false;
        RefreshAssignment();
    }

    void Assign(string trigger,string? command,string? mode=null)
    {
        try
        {
            bindings.Set(trigger,command,mode);
            selectedTrigger=trigger;
            MacroMode.IsChecked=false;
            foreach(var box in modifierBoxes)box.IsChecked=false;
            Status.Text=MouseButtons.Label(trigger)+"   ·   "+(command==null?"Unassigned":"Shortcut updated")+"   ·   Save profiles to apply";
        }
        catch(System.IO.InvalidDataException ex){Status.Text=ex.Message;}
        RefreshAssignment();
    }

    void UndoShortcut(object sender,RoutedEventArgs e)
    {
        bindings.Undo();
        MacroMode.IsChecked=false;
        RefreshAssignment();
        Status.Text="Undone. Save profiles to apply.";
    }
    void RemoveShortcut(object sender,RoutedEventArgs e)=>Assign(selectedTrigger,null);

    void RenderChoices()
    {
        if(ActionChoices==null || editing<0 || editing>=draft.Length)return;
        ActionGroups.Children.Clear();
        ActionChoices.Children.Clear();
        string query=ActionSearch.Text.Trim();
        foreach(string group in ShortcutAction.All.Select(x=>x.Group).Distinct())
        {
            var tab=CommandButton(group,()=>{
                actionGroup=group;
                ActionSearch.Clear();
                RenderChoices();
            },group==actionGroup && query=="");
            tab.Margin=new Thickness(0,0,4,5);
            tab.Padding=new Thickness(8,5,8,5);
            tab.FontSize=12;
            ActionGroups.Children.Add(tab);
        }
        bool macro=MacroMode.IsChecked==true;
        if(macro)
            foreach(int delay in new[]{100,250,500,1000})
                AddChoice($"Wait {delay} ms","wait "+delay,false);
        foreach(var item in ShortcutAction.All)
        {
            if(item.Command.StartsWith("CycleDpi") && (currentDevice!="G502" || macro))continue;
            if(query=="" ? item.Group!=actionGroup :
                !(item.Label+" "+item.Command+" "+item.Group).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
            AddChoice(item.Label,item.Command,item.Group is "Navigation" or "Keyboard" or "Media");
        }
        if(!macro && actionGroup=="Mouse" && query=="")
            foreach(var offer in draft[editing].Suggestions)
                AddChoice("Imported · "+offer.Label+" · "+offer.Mode,offer.Sequence,false,offer.Mode);
        if(ActionChoices.Children.Count==0)ActionChoices.Children.Add(CopyText("No matches. Try “arrow” or “media”."));
        ActionScroll.ScrollToTop();
    }

    string? draggedMode;
    void AddChoice(string title,string command,bool chord,string? presetMode=null)
    {
        string? MakeCommand()
        {
            var parts=modifierBoxes.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToList();
            if(parts.Count>0 && !chord){Status.Text="Clear modifiers before choosing a preset.";return null;}
            if(!parts.Contains(command))parts.Add(command);
            return string.Join("+",parts);
        }
        var option=CommandButton(title,()=>{
            if(MakeCommand() is not {} next)return;
            if(MacroMode.IsChecked==true)
            {
                if(!string.IsNullOrWhiteSpace(ActionCode.Text))next=ActionCode.Text.Trim()+"; "+next;
                if(next.Length>1000){ActionHelp.Text="Maximum command length reached.";return;}
                ActionCode.Text=next;
                foreach(var box in modifierBoxes)box.IsChecked=false;
                return;
            }
            Assign(selectedTrigger,next,presetMode??selectedMode);
        });
        var content=new DockPanel{Width=215};
        var grip=CopyText(MacroMode.IsChecked==true?"＋":"⠿",16);
        DockPanel.SetDock(grip,Dock.Right);
        content.Children.Add(grip);
        var label=CopyText(title,14,true);
        label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        content.Children.Add(label);
        option.Content=content;
        System.Windows.Automation.AutomationProperties.SetName(option,title);
        option.ToolTip=command;
        option.Margin=new Thickness(0,0,0,5);
        option.Padding=new Thickness(8,7,8,7);
        Point? start=null;
        option.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(option);
        option.PreviewMouseLeftButtonUp+=(_,_)=>start=null;
        option.PreviewMouseMove+=(_,e)=>{
            if(MacroMode.IsChecked==true || start is not {} origin || e.LeftButton!=MouseButtonState.Pressed)return;
            var delta=e.GetPosition(option)-origin;
            if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            start=null;
            option.ReleaseMouseCapture();
            if(MakeCommand() is not {} payload)return;
            draggedCommand=payload;draggedMode=presetMode;
            try {DragDrop.DoDragDrop(option,new System.Windows.DataObject("OpenHub.Assignment",payload),DragDropEffects.Copy);}
            finally {draggedCommand=draggedMode=null;}
        };
        ActionChoices.Children.Add(option);
    }

    void PreviewCommand()
    {
        var code=ActionCode.Text.Trim();
        UndoStep.IsEnabled=code.Contains(';');
        UseAction.IsEnabled=false;
        ActionHelp.Text="Click library actions to append steps. Separate custom steps with semicolons.";
        if(code.Length==0)return;
        try
        {
            new Binding(selectedTrigger,selectedMode,code).Compile();
            UseAction.IsEnabled=true;
            ActionHelp.ToolTip=ActionHelp.Text=ShortcutAction.Describe(code);
        }
        catch(System.IO.InvalidDataException ex){ActionHelp.Text=ex.Message;}
    }

    void ClearAction(object sender,RoutedEventArgs e)=>ActionCode.Clear();
    void PopStep(object sender,RoutedEventArgs e)
    {
        int cut=ActionCode.Text.LastIndexOf(';');
        if(cut>=0)ActionCode.Text=ActionCode.Text[..cut].TrimEnd();
    }
    void AcceptAction(object sender,RoutedEventArgs e)=>Assign(selectedTrigger,ActionCode.Text.Trim(),selectedMode);
}
