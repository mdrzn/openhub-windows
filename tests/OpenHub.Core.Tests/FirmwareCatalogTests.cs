using System.Text.Json;

namespace OpenHub.Core.Tests;

public class FirmwareCatalogTests
{
    static readonly Product Mouse = FirmwareCatalog.Products.Single(p=>p.Model=="G502");
    static readonly Package PackageForMouse = new(360025289793,"127.1.7",new(2019,2,7),"Note",Package.MouseUrl);

    static byte[] Page(string os="windows-Windows-10", string version="127.1.7") =>
        JsonSerializer.SerializeToUtf8Bytes(new {
            articles = new[] {new {id=360025289793L,title="G502 HERO Gaming Mouse Firmware Update",
                label_names = new[]{"webproduct="+Mouse.Id,"webos="+os},
                body=$"<b>Why Update?</b><p>Profile &amp; memory fixes</p> <b>Software Version: </b>{version} <b>Last Update: </b>2019-02-07<a href=\"{Package.MouseUrl}\">Download</a>"}},
            next_page="https://invalid.example/" });

    [Fact]
    public void ParseWindows()
    {
        var result=FirmwareCatalog.Parse(Mouse,Page());
        Assert.True(result.More);
        var item=Assert.Single(result.Packages);
        Assert.Equal(PackageForMouse with {Notes="Profile & memory fixes"},item);
        Assert.Empty(FirmwareCatalog.Parse(Mouse,Page("mac-macos-x")).Packages);
        Assert.Throws<InvalidDataException>(()=>FirmwareCatalog.Parse(Mouse,Page(version:"?")));
        Assert.Throws<InvalidDataException>(()=>FirmwareCatalog.Parse(Mouse with {Id="wrong"},Page()));
    }

    [Theory]
    [InlineData("127.3.10",false)]
    [InlineData("127.1.7",false)]
    [InlineData("127.1.6",true)]
    [InlineData("unavailable",false)]
    public void MouseVersionGuard(string installed,bool allowed) =>
        Assert.Equal(allowed,PackageForMouse.CanRun("G502",installed));

    [Fact]
    public void UnreviewedLinksBlocked()
    {
        Assert.Null((PackageForMouse with {Url=Package.MouseUrl+"?extra"}).Digest("G502"));
        Assert.Null((PackageForMouse with {Article=5}).Digest("G502"));
        Assert.Null(PackageForMouse.Digest("G560"));
        Assert.Null((PackageForMouse with {Version="127.4.0"}).Digest("G502"));
    }

    [Fact]
    public void SpeakerVersionIsNotFirmware()
    {
        var bt=new Package(35695571999639,"1.0.13",new(2025,10,17),"Bluetooth",Package.SpeakerUrl);
        Assert.Null(bt.Compare("G560","122.3.23"));
        Assert.True(bt.CanRun("G560","122.3.23"));
        Assert.False(bt.CanRun("G560","unavailable"));
    }

    [Fact]
    public void Weekly()
    {
        var now=DateTimeOffset.UtcNow;
        Assert.True(FirmwareCatalog.Due(now,null));
        Assert.False(FirmwareCatalog.Due(now,new(now.AddDays(-6),null)));
        Assert.True(FirmwareCatalog.Due(now,new(now.AddDays(-7),null)));
        Assert.True(FirmwareCatalog.Due(now,new(now.AddDays(1),null)));
    }
}
