using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Core.Tests.Fakes;

namespace OpenHub.Core.Tests.Features;

public class ColorLedEffectsTests
{
    const byte Index = 4;

    /// <summary>Two zones. Zone 0 lists effects [off, fixed, cycle]; zone 1 lists [fixed, breathing] (indexes differ from ids).</summary>
    static FakeHidppDevice TwoZoneDevice()
    {
        var fake = new FakeHidppDevice();
        ushort[][] effects = [[0x0000, 0x0001, 0x0003], [0x0001, 0x000A]];
        fake.Handlers[(Index, 0)] = _ => [2, 0, 0, 0, 1];
        fake.Handlers[(Index, 1)] = p => [p[0], 0, (byte)(p[0] == 0 ? 1 : 2), (byte)effects[p[0]].Length, 1];
        fake.Handlers[(Index, 2)] = p => [p[0], p[1], 0, (byte)effects[p[0]][p[1]], 0, 0, 0x1F, 0x40];
        fake.Handlers[(Index, 3)] = _ => [];
        fake.Handlers[(Index, 8)] = _ => [];
        return fake;
    }

    [Fact]
    public async Task Reads_zones_with_their_effect_lists()
    {
        using var d = new HidppDevice(TwoZoneDevice(), 0xFF);
        var zones = await new ColorLedEffects(d, Index).ReadZonesAsync();
        Assert.Equal(2, zones.Count);
        Assert.Equal("Primary", zones[0].LocationName);
        Assert.Equal("Logo", zones[1].LocationName);
        Assert.Equal(new ushort[] { 0, 1, 3 }, zones[0].Effects.Select(e => e.EffectId));
        Assert.Equal(8000, zones[1].Effects[0].DefaultPeriod);
    }

    [Fact]
    public async Task Fixed_colour_uses_the_zone_effect_index_and_ram_only_persistence()
    {
        var fake = TwoZoneDevice();
        using var d = new HidppDevice(fake, 0xFF);
        var leds = new ColorLedEffects(d, Index);
        var zones = await leds.ReadZonesAsync();

        await leds.SetZoneEffectAsync(zones[1], new LightEffect.Fixed(Rgb.Parse("#FD7600")));

        var set = fake.Handled.Last(m => m.Function == 3);
        Assert.Equal(new byte[] { 1, 0, 0xFD, 0x76, 0x00, 0x02, 0, 0, 0, 0, 0, 0, 0 }, set.Params[..13]);
    }

    [Fact]
    public void Breathing_and_cycle_payloads_follow_the_8070_layout()
    {
        Assert.Equal(new byte[] { 0x00, 0xB6, 0xFF, 0x0F, 0xA0, 0x00, 0x64, 0, 0, 0 },
            ColorLedEffects.EncodeParams(new LightEffect.Breathing(new Rgb(0x00, 0xB6, 0xFF), 4000, 100)));
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0x1F, 0x40, 0x50, 0, 0 },
            ColorLedEffects.EncodeParams(new LightEffect.Cycle(8000, 80)));
        Assert.Equal(new byte[10], ColorLedEffects.EncodeParams(new LightEffect.Off()));
        Assert.Equal(new byte[10], ColorLedEffects.EncodeParams(new LightEffect.Fixed(new Rgb(0, 0, 0))));
    }

    [Fact]
    public async Task Off_falls_back_to_black_fixed_when_zone_has_no_off_effect()
    {
        var fake = TwoZoneDevice();
        using var d = new HidppDevice(fake, 0xFF);
        var leds = new ColorLedEffects(d, Index);
        var zones = await leds.ReadZonesAsync();

        await leds.SetZoneEffectAsync(zones[0], new LightEffect.Off());
        await leds.SetZoneEffectAsync(zones[1], new LightEffect.Off());

        var sets = fake.Handled.Where(m => m.Function == 3).ToList();
        Assert.Equal(new byte[] { 0, 0 }, sets[0].Params[..2]);   // zone 0: its "off" effect at index 0
        Assert.Equal(new byte[] { 1, 0 }, sets[1].Params[..2]);   // zone 1: fixed (index 0) in black
        Assert.Equal(new byte[10], sets[1].Params[2..12]);
    }

    [Fact]
    public async Task Unsupported_effect_is_rejected_before_writing()
    {
        var fake = TwoZoneDevice();
        using var d = new HidppDevice(fake, 0xFF);
        var leds = new ColorLedEffects(d, Index);
        var zones = await leds.ReadZonesAsync();
        await Assert.ThrowsAsync<NotSupportedException>(() => leds.SetZoneEffectAsync(zones[0], new LightEffect.Breathing(new Rgb(1, 2, 3), 1000, 100)));
        Assert.DoesNotContain(fake.Handled, m => m.Function == 3);
    }

    [Fact]
    public async Task Software_control_claim_sends_enabled_and_persist_flags()
    {
        var fake = TwoZoneDevice();
        using var d = new HidppDevice(fake, 0xFF);
        await new ColorLedEffects(d, Index).SetSoftwareControlAsync(true);
        Assert.Equal(new byte[] { 1, 1 }, fake.Handled.Single(m => m.Function == 8).Params[..2]);
    }

    [Fact]
    public void Rgb_parses_hex_with_or_without_hash()
    {
        Assert.Equal(new Rgb(0x00, 0xFF, 0xFF), Rgb.Parse("#00ffff"));
        Assert.Equal(new Rgb(0xFD, 0x76, 0x00), Rgb.Parse("FD7600"));
        Assert.Throws<FormatException>(() => Rgb.Parse("#12345"));
    }
}
