using OpenHub.Core.Features;

namespace OpenHub.Core.Tests;
public class G512LayoutTests
{
    [Fact]
    public void FullIsoBoard()
    {
        Assert.Equal(105,G512Layout.Caps.Length);
        Assert.Equal(KeyboardLayout.Keys.Select(t=>t.Usage).Order(),G512Layout.Caps.Select(k=>k.Usage).Distinct().Order());
        Assert.All(G512Layout.Caps,k=>{
            Assert.InRange(k.X+k.Width,1,804); Assert.InRange(k.Y+k.Height,1,294);
            Assert.Equal(k.Usage,G512Layout.Usage(k.Scan&255,k.Scan>=256,0));
        });
    }
    [Theory]
    [InlineData(0x1C,false,0x0d,0x28)]
    [InlineData(0x1C,true,0x0d,0x58)]
    [InlineData(0x37,true,0x2c,0x46)]
    [InlineData(0x45,true,0x90,0x53)]
    [InlineData(0x45,false,0x13,0x48)]
    [InlineData(0x11,false,0x57,0x1a)]
    [InlineData(0x48,true,0x26,0x52)]
    [InlineData(0x48,false,0x68,0x60)]
    [InlineData(0x56,false,0xe2,0x64)]
    public void PhysicalKeys(int scan,bool extended,int vk,int id) => Assert.Equal(id,G512Layout.Usage(scan,extended,vk));
}
