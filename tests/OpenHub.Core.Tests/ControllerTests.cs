using OpenHub.Core.Hidpp;
using OpenHub.Core.Profiles;
using OpenHub.Core.Tests.Fakes;
using OpenHub.Hid;

namespace OpenHub.Core.Tests;

public class ControllerTests
{
    static readonly Profile Game = new("Game", "app.exe", 2400, 500, [], []);
    readonly FakeHidppDevice mouse = new() { Features = [(FeatureIds.AdjustableDpi, 0, 1), (FeatureIds.ReportRate, 0, 1)] };
    readonly Controller control;
    int dpi = 1400, ms = 1;
    bool running;
    public ControllerTests()
    {
        control = new(new GHubDetector(_ => running), pid => pid == 0xc08b ? mouse : null);
        mouse.Handlers[(1, 1)] = _ => [0, 0, 100, 0xe0, 50, 100, 0];
        mouse.Handlers[(1, 2)] = _ => [0, (byte)(dpi >> 8), (byte)dpi];
        mouse.Handlers[(1, 3)] = a => { dpi = (a[1] << 8) | a[2]; return []; };
        mouse.Handlers[(2, 0)] = _ => [0x8b];
        mouse.Handlers[(2, 1)] = _ => [(byte)ms];
        mouse.Handlers[(2, 2)] = a => { ms = a[0]; return []; };
    }

    [Fact]
    public async Task SwitchTwiceThenRestoreOriginal()
    {
        Assert.Equal("Applied", Assert.Single(await control.Run(Game)).State);
        Assert.Equal((2400, 2), (dpi, ms));
        await control.Run(Game with { Dpi = 1600, Hz = 125 });
        Assert.Equal((1600, 8), (dpi, ms));
        await control.Run(restore: true);
        Assert.Equal((1400, 1), (dpi, ms));
        Assert.False(control.Owned);
    }

    [Fact]
    public async Task GHubBlocksAllWrites()
    {
        running = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => control.Run(Game));
        Assert.Empty(mouse.Written);
        var status = Assert.Single(await control.Run());
        Assert.Equal(1400, status.Dpi);
        Assert.Equal(1000, status.Hz);
        Assert.False(control.Owned);
    }

    [Fact]
    public async Task UnsupportedDpiOrRateDoesNotChangeAnything()
    {
        Assert.NotEqual("Applied", Assert.Single(await control.Run(Game with { Dpi = 1533 })).State);
        mouse.Handlers[(2, 0)] = _ => [1];
        Assert.NotEqual("Applied", Assert.Single(await control.Run(Game)).State);
        Assert.Equal((1400, 1), (dpi, ms));
    }

    [Fact]
    public async Task ReleaseLightsWhenQuitting()
    {
        var keyboard = new FakeHidppDevice { Features = [(FeatureIds.ColorLedEffects, 0, 7)] };
        keyboard.Handlers[(1, 0)] = _ => [1];
        keyboard.Handlers[(1, 1)] = _ => [0, 0, 1, 1];
        keyboard.Handlers[(1, 2)] = _ => [0, 0, 0, 1];
        keyboard.Handlers[(1, 8)] = _ => [];
        keyboard.Handlers[(1, 3)] = _ => [];
        var controller = new Controller(new GHubDetector(_ => false), pid => pid == 0xc33c ? keyboard : null);
        var result = await controller.Run(Game with { Zones = [new("G512", 0, "Fixed", "#123456")] });
        Assert.Equal("Applied", Assert.Single(result).State);
        Assert.True(controller.Owned);
        Assert.Equal(new byte[] { 0, 0, 0x12, 0x34, 0x56 }, keyboard.Handled.Last().Params[..5]);
        await controller.Run(restore: true);
        Assert.False(controller.Owned);
        Assert.Equal(new byte[] { 0, 0 }, keyboard.Handled.Last().Params[..2]);
    }

    [Fact]
    public async Task AgentReturningDuringApplyStopsFurtherWrites()
    {
        mouse.Handlers[(1, 3)] = a => { dpi = (a[1] << 8) | a[2]; running = true; return []; };
        var row = Assert.Single(await control.Run(Game));
        Assert.NotEqual("Applied", row.State);
        Assert.Equal(1, ms);
        var count = mouse.Written.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => control.Run(restore: true));
        Assert.Equal(count, mouse.Written.Count);
        Assert.False(control.Owned);
    }

    [Fact]
    public async Task InterruptedApplyCanStillRestoreMouse()
    {
        using var cancel = new CancellationTokenSource();
        mouse.Handlers[(1, 3)] = a => { dpi = (a[1] << 8) | a[2]; cancel.Cancel(); return []; };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => control.Run(Game, token: cancel.Token));
        Assert.Equal((2400, 1), (dpi, ms));
        Assert.True(control.Owned);
        await control.Run(restore: true);
        Assert.Equal((1400, 1), (dpi, ms));
        Assert.False(control.Owned);
    }

    [Fact]
    public async Task FailedPollingVerificationKeepsBaselineForRecovery()
    {
        mouse.Handlers[(2, 2)] = _ => [];
        Assert.NotEqual("Applied", Assert.Single(await control.Run(Game)).State);
        Assert.True(control.Owned);
        await control.Run(restore: true);
        Assert.Equal((1400, 1), (dpi, ms));
        Assert.False(control.Owned);
    }

    [Fact]
    public async Task CycleOnlyWhileOwnedAndRestore()
    {
        int[] levels = [1400, 2400, 3200, 6400];
        await Assert.ThrowsAsync<InvalidOperationException>(() => control.CycleDpi(levels, default));
        await control.Run(Game with { Dpi = 1400 });
        foreach (var target in new[]{2400, 3200, 6400, 1400, 2400})
            Assert.Equal(target, await control.CycleDpi(levels, default));
        Assert.Equal(2, ms);
        await Assert.ThrowsAsync<InvalidDataException>(() => control.CycleDpi([1400, 1577], default));
        running = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => control.CycleDpi(levels, default));
        Assert.Equal(2400, dpi);
        running = false;
        await control.Run(restore:true);
        Assert.Equal((1400, 1), (dpi, ms));
    }

    [Theory]
    [InlineData(0, "Fixed", 2, true)]
    [InlineData(0, "Breathing", 2, true)]
    [InlineData(0, "Off", 2, false)]
    [InlineData(0, "Fixed", 3, false)]
    [InlineData(1, "Fixed", 2, false)]
    public async Task DpiBarsAreIndependentOfSensitivityAndLogo(int zone, string mode, byte type, bool lit)
    {
        mouse.Features.Add((FeatureIds.ColorLedEffects, 0, 3));
        mouse.Features.Add((0x1300, 0, 0));
        mouse.Handlers[(3, 0)] = _ => [2];
        mouse.Handlers[(3, 1)] = a => [a[0], 0, (byte)(a[0]+1), 2];
        mouse.Handlers[(3, 2)] = a => [a[0], a[1], 0, a[1]==0 ? (byte)1 : (byte)10];
        mouse.Handlers[(3, 8)] = _ => [];
        mouse.Handlers[(3, 3)] = _ => [];
        mouse.Handlers[(4, 1)] = _ => [0, type, 3];
        mouse.Handlers[(4, 5)] = _ => [];
        var result = await control.Run(Game with { Dpi=1400, Zones=[new("G502", zone, mode)] });
        Assert.Equal("Applied", Assert.Single(result).State);
        Assert.Equal(1400,dpi);
        var writes=mouse.Handled.Where(x=>x.FeatureIndex==4 && x.Function==5);
        if(lit) Assert.Equal(new byte[]{0,0,2,0,3},Assert.Single(writes).Params[..5]);
        else Assert.Empty(writes);
        Assert.DoesNotContain(mouse.Handled,x=>x.FeatureIndex==4 && x.Function==7);
    }
}
