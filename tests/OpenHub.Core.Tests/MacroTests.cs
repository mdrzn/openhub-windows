using OpenHub.Core.Input;

namespace OpenHub.Core.Tests;

public class MacroTests
{
    sealed class Output : IKeyOutput
    {
        public readonly List<int> Calls = [];
        public int Fail;
        public void Send(byte key, bool down)
        {
            if (Fail == key && down) throw new IOException();
            Calls.Add(down ? key : -key);
        }
    }

    [Fact]
    public async Task ChordAndDelay()
    {
        var o = new Output();
        await new MacroPlayer(o).Run(new("F9", "Once", "Ctrl+Shift+S; wait 20; Enter"), () => true, default);
        Assert.Equal([17, 16, 83, -83, -16, -17, 13, -13], o.Calls);
    }

    [Fact]
    public async Task FocusLostBeforeSecondKey()
    {
        var o = new Output();
        await new MacroPlayer(o).Run(new("F9", "Once", "Ctrl+C"), () => o.Calls.Count == 0, default);
        Assert.Equal([17, -17], o.Calls);
    }

    [Fact]
    public async Task FailedEmissionReleasesModifiers()
    {
        var o = new Output { Fail = 65 };
        await Assert.ThrowsAsync<IOException>(() => new MacroPlayer(o).Run(new("F3", "Once", "Ctrl+A"), () => true, default));
        Assert.Equal([17, -17], o.Calls);
    }

    [Theory]
    [InlineData("Hold")]
    [InlineData("Toggle")]
    [InlineData("Repeat")]
    public async Task InterruptedPlaybackReleasesKeys(string mode)
    {
        var o = new Output();
        using var stop = new CancellationTokenSource();
        var run = new MacroPlayer(o).Run(new("G502 bit 7", mode, "Shift+X"), () => true, stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.Equal([16, 88, -88, -16], o.Calls);
    }

    [Theory]
    [InlineData("Ctrl++")]
    [InlineData("wait 50")]
    [InlineData("Ctrl+Ctrl+T")]
    [InlineData("A+B")]
    [InlineData("Ctrl+F1")]
    [InlineData("T;wait -5")]
    public void InvalidOrRecursive(string text) => Assert.Throws<InvalidDataException>(() => Binding.Validate([new("F1", "Once", text)]));
}
