using OpenHub.Core.Features;
namespace OpenHub.Core.Tests;

public class SceneTests
{
    [Fact]
    public void ClampedMeterAndBrightness()
    {
        var meter = new Scene(SceneMode.Playback, new(100, 50, 20), 5000, 50);
        Assert.Equal(default, meter.At(0, 0, 1, -1, default));
        Assert.Equal(new Rgb(50, 25, 10), meter.At(0, 0, 1, 2, default));
        Assert.Equal(new Rgb(25, 12, 5), meter.At(0, 0, 1, 0.25, default));
    }
    [Fact]
    public void StaticScreenUsesOnlySourceSample()
    {
        var screen = new Scene(SceneMode.Screen, default, 3000, 100);
        Assert.Equal(new Rgb(15, 76, 200), screen.At(400, 0, 1, 0, new(15, 76, 200)));
    }
    [Fact]
    public void WaveIsStaggeredAndPulseIsInPhase()
    {
        var wave = new Scene(SceneMode.Wave, new(60, 200, 40), 4000, 95);
        Assert.NotEqual(wave.At(0, 0, 4, 0, default), wave.At(0, 1, 4, 0, default));
        Assert.Equal(wave.At(0, 0, 4, 0, default), wave.At(4000, 0, 4, 0, default));
        var pulse = wave with { Mode = SceneMode.Pulse };
        Assert.Equal(pulse.At(50, 0, 4, 0, default), pulse.At(50, 1, 4, 0, default));
    }
}
