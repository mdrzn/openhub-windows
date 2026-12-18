using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Profiles;
using OpenHub.Core.Tests.Fakes;
using OpenHub.Hid;

namespace OpenHub.Core.Tests;
public class GamingAudioTests
{
    [Theory]
    [InlineData(8,59,35)]
    [InlineData(9,0,70)]
    [InlineData(22,59,70)]
    [InlineData(23,0,35)]
    [InlineData(0,0,35)]
    public void Night(int h,int m,int expected) => Assert.Equal(expected, G560Bass.Target(new TimeOnly(h,m)));

    [Fact]
    public async Task VerifiedBass()
    {
        var io = new FakeHidppDevice { Features = [(0x8305,0,1)] };
        byte value=70;
        int writes=0;
        io.Handlers[(1,0)]=_=>[value];
        io.Handlers[(1,1)]=args=>{writes++;value=args[0];return [];};
        using var dev=new HidppDevice(io,0xff);
        await G560Bass.Apply(dev,70,()=>{});
        Assert.Equal(0,writes);
        await Assert.ThrowsAsync<OperationCanceledException>(()=>G560Bass.Apply(dev,35,()=>throw new OperationCanceledException()));
        Assert.Equal(0,writes);
        Assert.Equal(35,await G560Bass.Apply(dev,35,()=>{}));
        Assert.Equal(1,writes);
        io.Handlers[(1,1)]=_=>[];
        await Assert.ThrowsAsync<IOException>(()=>G560Bass.Apply(dev,70,()=>{}));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>G560Bass.Apply(dev,101,()=>{}));
    }

    [Fact]
    public async Task NativeKeyOnlyInLiveMode()
    {
        var io = new FakeHidppDevice { Features = [(0x1f20,0,4),(0x8010,0,1)] };
        io.Handlers[(1,0)]=_=>[0x0f,0x80,0];
        io.Handlers[(2,2)]=_=>[];
        var controller=new Controller(new GHubDetector(_=>false), pid=>pid==0xb1f ? io:null);
        await controller.Run();
        Assert.DoesNotContain(io.Handled,m=>m.FeatureIndex==2);
        await controller.Run(new Profile("Desktop","",0,0,[],[]));
        var release=Assert.Single(io.Handled,m=>m.FeatureIndex==2);
        Assert.Equal(2,release.Function);
        Assert.Equal(0,release.Params[0]);
    }
}
