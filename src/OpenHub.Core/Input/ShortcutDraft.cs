namespace OpenHub.Core.Input;

public sealed class ShortcutDraft
{
    readonly Stack<Binding[]> history = new();
    Binding[] current = [];
    public IReadOnlyList<Binding> Items => current;
    public bool CanUndo => history.Count != 0;
    public Binding? Find(string trigger) => Array.Find(current, b=>b.Trigger==trigger);

    public void Load(IEnumerable<Binding> saved)
    {
        current=saved.ToArray();
        history.Clear();
    }

    public void Set(string trigger,string? command,string? mode=null)
    {
        var before=Find(trigger);
        var next=current.ToList();
        if(before!=null) next.Remove(before);
        if(command!=null)
        {
            var rule=new Binding(trigger,mode??before?.Mode??"Once",command);
            if(rule==before)return;
            next.Insert(before==null?next.Count:Array.IndexOf(current,before),rule);
        }
        else if(before==null)return;
        var updated=next.ToArray();
        Binding.Validate(updated);
        history.Push(current);
        current=updated;
    }

    public void Undo()
    {
        if(history.TryPop(out var previous))current=previous;
    }
}
