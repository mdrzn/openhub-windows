using OpenHub.Core.Input;
using OpenHub.Core.Features;

namespace OpenHub.Core.Tests;

public class ShortcutActionTests
{
    [Fact]
    public void EveryPresetCompiles()
    {
        foreach(var action in ShortcutAction.All)
            new Binding("G502 bit 8","Once",action.Command).Compile();
    }

    [Theory]
    [InlineData(6,"G7","Right",39)]
    [InlineData(7,"G8","Left",37)]
    public void VideoButtonsEmitArrowKeys(int bit,string label,string command,int virtualKey)
    {
        var b=new Binding($"G502 bit {bit}","Once",command);
        Assert.StartsWith(label,MouseButtons.Label(b.Trigger));
        Assert.Contains("arrow",ShortcutAction.Describe(command));
        Assert.Equal(virtualKey,Assert.Single(Assert.Single(b.Compile()).Keys));
        Assert.NotEqual(ShortcutAction.Describe("click "+command),ShortcutAction.Describe(command));
    }

    [Fact]
    public void DescribeMacro()
    {
        Assert.Equal("Copy  ›  wait 250  ›  Paste",ShortcutAction.Describe("Ctrl+C; wait 250; Ctrl+V"));
    }
}
