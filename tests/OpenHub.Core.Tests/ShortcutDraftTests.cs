using OpenHub.Core.Input;
namespace OpenHub.Core.Tests;

public class ShortcutDraftTests
{
    const string G7="G502 bit 6", G8="G502 bit 7";
    [Fact]
    public void ReassignAndUndoPreserveOrderModeAndOtherBindings()
    {
        Binding[] original=[new(G7,"Repeat","Right"),new(G8,"Once","Left"),new("F1","Once","Mute")];
        var draft=new ShortcutDraft();
        draft.Load(original);
        draft.Set(G7,"Down");
        Assert.Equal("Repeat",draft.Find(G7)!.Mode);
        Assert.Equal("Right",original[0].Sequence);
        draft.Set(G8,null);
        Assert.Null(draft.Find(G8));
        draft.Undo();draft.Undo();
        Assert.Equal(original,draft.Items);
        Assert.False(draft.CanUndo);
    }
    [Fact]
    public void InvalidDropDoesNotChangeHistory()
    {
        var draft=new ShortcutDraft();
        draft.Load([new("F1","Once","Mute")]);
        Assert.Throws<InvalidDataException>(()=>draft.Set(G8,"CycleDpi 800 1600"));
        Assert.Throws<InvalidDataException>(()=>draft.Set(G7,"F1"));
        Assert.Throws<InvalidDataException>(()=>draft.Set(G7,"Left; Right","Hold"));
        Assert.Single(draft.Items);
        Assert.False(draft.CanUndo);
    }
    [Fact]
    public void NoUndoAcrossProfilesOrIdenticalDrop()
    {
        var draft=new ShortcutDraft();
        draft.Set(G7,"Right");
        draft.Set(G7,"Right");
        draft.Undo();
        Assert.Empty(draft.Items);
        draft.Set(G8,"Left");
        draft.Load([]);
        draft.Undo();
        Assert.Empty(draft.Items);
    }
}
