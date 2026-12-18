using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;
using OpenHub.Hid;

namespace OpenHub.Core.Tests;

public class CommunityTests
{
    [Fact]
    public void CatalogSeparatesUnknownHardware()
    {
        Assert.Equal(5,DeviceCatalog.All.Select(d=>d.ProductId).Distinct().Count());
        Assert.Null(DeviceCatalog.Find(0xffff));
        Assert.Equal(0,DeviceCatalog.Zones("unverified"));
        Assert.Equal(0,DeviceCatalog.Zones("C920"));
        Assert.Equal(9,DeviceCatalog.All.Sum(d=>d.Zones));
    }

    [Theory]
    [InlineData(255)]
    [InlineData(3)]
    public async Task DiscoveryNeverCallsAdvertisedDeviceControls(byte index)
    {
        var io=new FakeHidppDevice {DeviceIndex=index,Name="PRIVATE"};
        io.Features.Add((0x00d0,0,1));
        io.Features.Add((0x8070,0,2));
        io.Features.Add((0x0004,0,2));
        var result=await CommunityCheck.Test(io,index,default);
        Assert.Equal(CheckState.Stable,result.State);
        var report=CommunityCheck.Report(0xbeef,0xff00,[result]);
        Assert.Contains("8070 v2",report);
        Assert.DoesNotContain("PRIVATE",report);
        var brief=CommunityCheck.ShortReply(0xbeef,0xff00,[result]);
        Assert.DoesNotContain("PRIVATE",brief);
        Assert.Contains("8070.2.00",brief);
        Assert.True(brief.Length<report.Length);
        Assert.All(io.Written,bytes=>{
            var msg=HidppMessage.TryParse(bytes)!;
            Assert.Equal(index,msg.DeviceIndex);
            Assert.True(msg.FeatureIndex<=1 && msg.Function<=1);
        });
    }

    [Fact]
    public async Task DetectChangedFeatureTable()
    {
        var io=new FakeHidppDevice();
        var result=await CommunityCheck.Test(io,255,default,round=>{
            if(round==2)io.Features.Add((0x8070,0,0));
        });
        Assert.Equal(CheckState.Changed,result.State);
    }

    [Fact]
    public async Task AbsentFeatureSetIsNotSuccess()
    {
        var io=new FakeHidppDevice {Features=[]};
        Assert.Equal(CheckState.NoTable,(await CommunityCheck.Test(io,255,default)).State);
    }

    [Fact]
    public async Task CancelStopsEnumeration()
    {
        using var cts=new CancellationTokenSource();
        var io=new FakeHidppDevice();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CommunityCheck.Test(io,255,cts.Token,
            round=>{if(round==2) cts.Cancel();}));
    }

    [Fact]
    public async Task SilenceIsReportedWithoutPathOrStackTrace()
    {
        var io=new FakeHidppDevice {Silent=true};
        Assert.Equal(CheckState.Timeout,(await CommunityCheck.Test(io,255,default,timeoutMs:20)).State);
        io.Override=_=>throw new IOException("PRIVATE");
        io.Silent=false;
        var result=await CommunityCheck.Test(io,255,default);
        Assert.Equal(CheckState.Unavailable,result.State);
        Assert.DoesNotContain("PRIVATE",CommunityCheck.Report(0xbeef,0xff00,[result]));
    }
}
