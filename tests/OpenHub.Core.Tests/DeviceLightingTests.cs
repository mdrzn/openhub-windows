using OpenHub.Core.Profiles;

namespace OpenHub.Core.Tests;

public class DeviceLightingTests
{
    static readonly Profile Desktop=new("Desktop","",1400,1000,
        [new("G512",0,"Fixed"),new("G502",1,"Cycle")],[])
        {Keyboard=new("#00DCFF",new(){[4]="#FF9042"})};

    [Fact]
    public void EquivalentColoursAreCleanAfterReload()
    {
        var before=DeviceLighting.Read(Desktop,"G512");
        Assert.True(before.Matches(DeviceLighting.Read(Desktop with
            {Keyboard=new("#00DCFF",new(){[4]="#FF9042"})},"G512")));
        Assert.False(before.Matches(before with{Paint=null}));
        Assert.False(before.Matches(before with{Paint=new("#00DCFF",new(){[5]="#FF9042"})}));
    }

    [Fact]
    public void SavingMouseLightingIgnoresUnrelatedChanges()
    {
        var game=Desktop with{Name="Game",Exe="game.exe"};
        var stored=new Catalog([Desktop,game],false);
        var draft=Desktop with{Dpi=200,Hz=125,Keyboard=null};
        var light=new DeviceLighting("G502",[new("G502",1,"Fixed","#FF0000")]);
        var copy=light.SaveTo(stored,draft);
        var after=copy.Profiles[0];
        Assert.Equal(1400,after.Dpi);
        Assert.Equal(1000,after.Hz);
        Assert.False(copy.AutoSwitch);
        Assert.Same(game,copy.Profiles[1]);
        Assert.Same(Desktop.Keyboard,after.Keyboard);
        Assert.True(light.Matches(DeviceLighting.Read(after,"G502")));
        Assert.Equal("Cycle",Desktop.Zones[1].Mode);
    }

    [Fact]
    public void RejectsWrongDeviceAndUnknownProfile()
    {
        var other=new DeviceLighting("G502",Desktop.Zones);
        Assert.Throws<InvalidDataException>(()=>other.Merge(Desktop));
        Assert.Throws<InvalidOperationException>(()=>other.SaveTo(new([Desktop]),Desktop with{Name="New"}));
    }
}
