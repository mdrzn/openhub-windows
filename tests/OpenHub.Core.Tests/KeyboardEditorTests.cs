using OpenHub.Core.Features;

namespace OpenHub.Core.Tests;

public class KeyboardEditorTests
{
    static KeyboardLook Cyan => new(new("G512",0,"Fixed","#00DCFF"), null);
    static HashSet<byte> Wasd => new(KeyboardGroups.Named["WASD"]);

    [Fact]
    public void SingleGroupAndBackgroundAreIndependent()
    {
        var red=Cyan.SetColour(Wasd,"ff0000");
        var painted=red.SetColour(new HashSet<byte>{4},"#FFFF00").Background("#009988");
        Assert.Equal("#FF0000",red.Colour(4));
        Assert.Equal("#FFFF00",painted.Colour(4));
        Assert.Equal("#FF0000",painted.Colour(0x1a));
        Assert.Equal("#009988",painted.Colour(0x2c));
        Assert.Equal("#009988",painted.Erase(Wasd).Colour(0x1a));
        Assert.True(red.Erase(Wasd).Same(Cyan));
        Assert.True(red.SetColour(Wasd,"#00dcff").Same(Cyan));
    }

    [Fact]
    public void MultipleGroupsAndAll()
    {
        var colours=Cyan.SetColour(Wasd,"FF0000").SetColour(KeyboardGroups.Named["Arrows"].ToHashSet(),"FFFFFF");
        Assert.Equal(8,colours.Paint!.Overrides.Count);
        var all=colours.SetColour(KeyboardGroups.All,"000000");
        Assert.Null(all.Paint);
        Assert.All(KeyboardGroups.All,id=>Assert.Equal("#000000",all.Colour(id)));
        Assert.Equal(8,colours.Paint.Overrides.Count);
        Assert.True(colours.Same(colours.SetColour(new HashSet<byte>(),"FFFFFF")));
    }

    [Fact]
    public void WavePreservesStaticAccents()
    {
        var wave=Cyan.SetColour(Wasd,"ff0000").SetEffect("Wave").Timing(2500,70);
        wave.Paint!.Validate();
        Assert.Equal(new Rgb(255,0,0),wave.Paint.Frame(700)[4]);
        Assert.Equal(new Rgb(255,0,0),wave.Paint.Frame(1300)[4]);
        Assert.True(wave.Erase(Wasd).Paint!.Wave);
        Assert.Equal("Fixed",wave.SetEffect("Fixed").Effect);
        Assert.Null(wave.SetEffect("Cycle").Paint);
    }

    [Fact]
    public void WholeBoardOnlyEffects()
    {
        var pulse=Cyan.SetEffect("Breathing").Background("#FF0000");
        Assert.Equal("Breathing",pulse.Effect);
        Assert.Throws<InvalidOperationException>(()=>pulse.SetColour(Wasd,"FF0000"));
        Assert.Equal("#000000",Cyan.SetEffect("Off").SetColour(Wasd,"ff0000").Colour(0x2c));
        Assert.Throws<FormatException>(()=>Cyan.SetColour(Wasd,"ZZZZZZ"));
    }

    [Fact]
    public void MarqueeWorksInBothDirectionsAndMatchesAllKeyCentres()
    {
        foreach(var k in G512Layout.Caps)
        {
            double x=k.X+k.Width/2, y=k.Y+8+k.Height/2;
            Assert.Equal(k.Usage,Assert.Single(KeyboardGroups.Box(x,y,x,y)));
        }
        var arrows=KeyboardGroups.Named["Arrows"];
        Assert.True(KeyboardGroups.Box(550,218,639,274).SetEquals(arrows));
        Assert.True(KeyboardGroups.Box(639,274,550,218).SetEquals(arrows));
        Assert.Empty(KeyboardGroups.Box(15,10,75,25));
    }
}
