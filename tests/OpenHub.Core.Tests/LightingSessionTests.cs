using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Profiles;
using OpenHub.Core.Tests.Fakes;
using OpenHub.Hid;

namespace OpenHub.Core.Tests;

public class LightingSessionTests
{
    static readonly Profile Desktop = new("Desktop", "", 0, 0, [new("G512", 0, "Fixed", "#002244")], []);
    readonly List<byte[]> frames = [];
    readonly Dictionary<byte, Rgb> initial = KeyboardLayout.Keys.ToDictionary(k => k.Usage, k => new Rgb(k.Usage, 15, 17));
    bool incomplete;

    FakeHidppDevice Open()
    {
        var io = new FakeHidppDevice { Features = [(0x8070, 0, 7), (0x8080, 0, 2)] };
        io.Handlers[(1, 0)] = _ => [1];
        io.Handlers[(1, 1)] = _ => [0, 0, 1, 1];
        io.Handlers[(1, 2)] = _ => [0, 0, 0, 1];
        io.Handlers[(1, 8)] = _ => [];
        io.Handlers[(1, 3)] = _ => [];
        io.Handlers[(2, 1)] = _ => [0, 105];
        io.Handlers[(2, 5)] = _ => [];
        io.Override = request =>
        {
            if (request.FeatureIndex != 2) return null;
            if (request.Function == 2)
            {
                var data = new byte[60];
                request.Params[..4].CopyTo(data, 0);
                int pos = 4;
                foreach (var (id, color) in initial.Skip(request.Params[3]).Take(14))
                {
                    data[pos++] = incomplete ? (byte)0 : id;
                    data[pos++] = color.R; data[pos++] = color.G; data[pos++] = color.B;
                }
                return new HidppMessage(18, 255, 2, request.FunctionSwId, data).ToBytes();
            }
            if (request.Function != 3) return null;
            frames.Add(request.Params);
            return new HidppMessage(17, 255, 2, request.FunctionSwId, new byte[16]).ToBytes();
        };
        return io;
    }

    [Theory]
    [InlineData("G502",0xc08b)]
    [InlineData("G733",0x0b1f)]
    [InlineData("G560",0x0a78)]
    public async Task LightingDoesNotRequireMouseOrAudioControls(string model,int id)
    {
        // Only illumination is implemented. An attempt to access DPI, report
        // rate, battery or mute routing would fail this preview.
        var io=Open();
        var c=new Controller(new(_=>false),pid=>{Assert.Equal(id,pid);return io;});
        var edit=new DeviceLighting(model,[new(model,0,"Fixed","#123456")]);
        var result=await c.PreviewLights(edit);
        Assert.Equal("Applied",result.State);
        Assert.Contains(io.Handled,m=>m.FeatureIndex==1 && m.Function==3);
        Assert.Empty(frames);
        Assert.True(c.Owned);
        Assert.Equal("Applied",(await c.PreviewLights(new(model,[new(model,0,"Unchanged")]))).State);
        Assert.False(c.Owned);
    }

    [Fact]
    public async Task UnavailablePreviewDoesNotFallBackToAnotherDevice()
    {
        var c=new Controller(new(_=>false),pid=>{Assert.Equal(0xc33c,pid);return null;});
        var result=await c.PreviewLights(DeviceLighting.Read(Desktop,"G512"));
        Assert.Equal("Disconnected",result.State);
        Assert.False(c.Owned);
    }

    [Fact]
    public async Task PreviewOnlyTouchesChangedKeysAndRestoresThem()
    {
        var c=new Controller(new(_=>false),pid=>{Assert.Equal(0xc33c,pid);return Open();});
        var original=DeviceLighting.Read(Desktop with{Keyboard=new("#123456",new(){[4]="#FFFF00"})},"G512");
        var edit=original with{Paint=new("#123456",new(){[4]="#00FFFF"})};
        Assert.Equal("Applied",(await c.PreviewLights(original)).State);
        Assert.Equal(8,frames.Count);
        await c.PreviewLights(edit);
        Assert.Equal(new byte[]{4,0,255,255},Assert.Single(frames.Skip(8))[4..8]);
        await c.PreviewLights(edit);
        Assert.Equal(9,frames.Count);
        await c.PreviewLights(original);
        Assert.Equal(new byte[]{4,255,255,0},Assert.Single(frames.Skip(9))[4..8]);
    }

    [Fact]
    public async Task PreviewRespectsGHubAndCancellation()
    {
        var c=new Controller(new(_=>true),_=>throw new Exception("Unexpected device access"));
        var light=DeviceLighting.Read(Desktop,"G512");
        await Assert.ThrowsAsync<InvalidOperationException>(()=>c.PreviewLights(light));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>c.PreviewLights(light,new CancellationToken(true)));
    }

    [Fact]
    public async Task KeyPaintRoundtripRestoresCachedColours()
    {
        var c = new Controller(new(_ => false), pid => pid == 0xc33c ? Open() : null);
        var profile = Desktop with { Keyboard = new("#123456", new() { [4] = "#FFFF00" }) };
        Assert.Equal("Applied", Assert.Single(await c.Run(profile)).State);
        Assert.Equal(8, frames.Count);
        Assert.Equal(new byte[] { 4, 255, 255, 0 }, frames[0][4..8]);
        await c.Run(restore: true);
        Assert.Equal(16, frames.Count);
        Assert.Equal(PerKeyLights.Pack(initial).SelectMany(x => x), frames.Skip(8).SelectMany(x => x));
        Assert.False(c.Owned);
    }

    [Fact]
    public async Task NoColourWriteWithoutBaseline()
    {
        incomplete = true;
        var c = new Controller(new(_ => false), pid => pid == 0xc33c ? Open() : null);
        Assert.NotEqual("Applied", Assert.Single(await c.Run(Desktop with { Keyboard = new("#112233", new()) })).State);
        Assert.Empty(frames);
        Assert.False(c.Owned);
    }

    sealed class Sample : ISceneSample
    {
        public int Count;
        public bool Disposed;
        public readonly TaskCompletionSource Seen = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public (double, Rgb) Read() { Count++; Seen.TrySetResult(); return (0.5, new Rgb(1, 2, 3)); }
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public async Task StopsSourceBeforeChangingProfile()
    {
        var c = new Controller(new(_ => false), pid => pid == 0xc33c ? Open() : null);
        var sample = new Sample();
        try
        {
            await c.Run(Desktop, scene: new(SceneMode.Playback, new(80, 90, 100), 5000, 50), samples: () => sample);
            await sample.Seen.Task.WaitAsync(TimeSpan.FromSeconds(4));
            await c.Run(Desktop);
            Assert.True(sample.Disposed);
            Assert.Null(c.AnimationError);
        }
        finally { await c.Run(restore: true); }
    }
}
