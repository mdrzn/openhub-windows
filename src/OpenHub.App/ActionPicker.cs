using OpenHub.Core.Input;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using Button=System.Windows.Controls.Button;
using CheckBox=System.Windows.Controls.CheckBox;
using Binding=OpenHub.Core.Input.Binding;
using MouseButtons=OpenHub.Core.Features.MouseButtons;

namespace OpenHub.App;

public partial class MainWindow
{
    Action<string>? applyCommand;
    Binding? targetBinding;
    string actionGroup="Navigation";
    readonly List<CheckBox> modifierBoxes=[];

    void InitPicker()
    {
        ActionSearch.TextChanged+=(_,_)=>RenderChoices();
        ActionCode.TextChanged+=(_,_)=>PreviewCommand();
        MacroMode.Checked+=(_,_)=>RenderChoices();
        MacroMode.Unchecked+=(_,_)=>RenderChoices();
        PreviewKeyDown+=(_,e)=>{
            if(applyCommand!=null && e.Key==Key.Escape){CancelAction(this,e);e.Handled=true;}
            if(applyCommand!=null && e.Key==Key.S && Keyboard.Modifiers==ModifierKeys.Control)
            {
                e.Handled=true;
                if(UseAction.IsEnabled){AcceptAction(this,e);if(!inspect)SaveClick(SaveProfiles,e);}
            }
        };
        foreach(string name in new[]{"Ctrl","Shift","Alt","Win"})
        {
            var box=new CheckBox{Content=name,Foreground=Foreground,Margin=new Thickness(0,6,16,6)};
            modifierBoxes.Add(box);
            ModifiersRow.Children.Add(box);
        }
    }

    void PickAction(Binding binding,Action<string> apply)
    {
        targetBinding=binding;
        applyCommand=apply;
        ActionTitle.Text="Choose action   /   "+MouseButtons.Label(binding.Trigger);
        actionGroup=ShortcutAction.All.FirstOrDefault(x=>x.Command==binding.Sequence)?.Group??"Navigation";
        ActionSearch.Clear();
        ActionCode.Text=binding.Sequence;
        AdvancedAction.IsExpanded=false;
        MacroMode.IsChecked=binding.Sequence.Contains(';');
        foreach(var box in modifierBoxes)box.IsChecked=false;
        ActionOverlay.Visibility=Visibility.Visible;
        Shell.IsEnabled=false;
        RenderChoices();
        ActionSearch.Focus();
    }

    void RenderChoices()
    {
        if(targetBinding==null)return;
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
            tab.Margin=new Thickness(0,0,0,5);
            ActionGroups.Children.Add(tab);
        }
        bool macro=MacroMode.IsChecked==true;
        if(macro)
            foreach(int delay in new[]{100,250,500,1000})
                AddChoice($"Wait {delay} ms","wait "+delay,false);
        foreach(var item in ShortcutAction.All)
        {
            if(item.Command.StartsWith("CycleDpi") && (targetBinding.Trigger!="G502 bit 8" || targetBinding.Mode!="Once" || macro))continue;
            if(query=="" ? item.Group!=actionGroup :
                !(item.Label+" "+item.Command+" "+item.Group).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
            AddChoice(item.Label,item.Command,item.Group is "Navigation" or "Keyboard" or "Media");
        }
        if(ActionChoices.Children.Count==0)ActionChoices.Children.Add(CopyText("No matches. Try “arrow”, “volume” or “Ctrl” instead."));
        ActionScroll.ScrollToTop();
        PreviewCommand();
    }

    void AddChoice(string title,string command,bool chord)
    {
        var option=CommandButton(title,()=>{
            var parts=modifierBoxes.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToList();
            if(parts.Count>0 && !chord){ ActionHelp.Text="Clear modifiers before choosing a preset.";return; }
            if(!parts.Contains(command))parts.Add(command);
            string next=string.Join("+",parts);
            if(MacroMode.IsChecked==true && !string.IsNullOrWhiteSpace(ActionCode.Text))
                next=ActionCode.Text.Trim()+"; "+next;
            if(next.Length>1000){ActionHelp.Text="Maximum command length reached.";return;}
            ActionCode.Text=next;
            foreach(var box in modifierBoxes)box.IsChecked=false;
            PreviewCommand();
        });
        option.ToolTip=command;
        option.MinWidth=title.Length<=3?53:128;
        option.Margin=new Thickness(0,0,6,6);
        ActionChoices.Children.Add(option);
    }

    void PreviewCommand()
    {
        if(targetBinding==null)return;
        string code=ActionCode.Text.Trim();
        ActionPreview.ToolTip=ActionPreview.Text=ShortcutAction.Describe(code);
        UndoStep.Visibility=ShowIf(code.Contains(';'));
        UseAction.IsEnabled=false;
        ActionHelp.Foreground=(System.Windows.Media.Brush)Resources["Hint"];
        ActionHelp.Text=MacroMode.IsChecked==true?"Each choice adds a step. Clear to start a new macro.":
            "Choose a key or preset. Use action updates the draft, then Save profiles applies it.";
        if(code.Length==0)return;
        try
        {
            if(targetBinding.Trigger=="Choose key")throw new System.IO.InvalidDataException("Choose a button in the shortcut row first.");
            (targetBinding with {Sequence=code}).Compile();
            UseAction.IsEnabled=true;
        }
        catch(System.IO.InvalidDataException ex)
        {
            ActionHelp.Foreground=System.Windows.Media.Brushes.SandyBrown;
            ActionHelp.Text=ex.Message;
        }
    }

    void ClearAction(object sender,RoutedEventArgs e)
    {
        ActionCode.Clear();
        foreach(var box in modifierBoxes)box.IsChecked=false;
    }

    void PopStep(object sender,RoutedEventArgs e)
    {
        int cut=ActionCode.Text.LastIndexOf(';');
        if(cut>=0)ActionCode.Text=ActionCode.Text[..cut].TrimEnd();
    }

    void CancelAction(object sender,RoutedEventArgs e)
    {
        ActionOverlay.Visibility=Visibility.Collapsed;
        Shell.IsEnabled=true;
        applyCommand=null;
        targetBinding=null;
    }

    void AcceptAction(object sender,RoutedEventArgs e)
    {
        if(!UseAction.IsEnabled)return;
        applyCommand?.Invoke(ActionCode.Text.Trim());
        CancelAction(sender,e);
        Status.Text="Shortcut ready. Save profiles to apply.";
    }
}
