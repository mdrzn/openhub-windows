using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Features;

public sealed record LedZoneEffect(byte Index, ushort EffectId, ushort Capabilities, ushort DefaultPeriod);

public sealed record LedZone(byte Index, ushort Location, IReadOnlyList<LedZoneEffect> Effects)
{
    static readonly string[] Locations = ["Undefined", "Primary", "Logo", "Left", "Right", "Combined", "Primary1", "Primary2", "Primary3", "Primary4", "Primary5", "Primary6"];

    public string LocationName => Location < Locations.Length ? Locations[Location] : $"Location{Location}";
}

/// <summary>
/// Feature 0x8070 (Color LED Effects). Each zone lists its own effects, and SetZoneEffect takes the index in that
/// list, not the effect id, so zones are read first. Layouts: libratbag hidpp20.c and OpenRGB's HID++ 2.0 controller.
/// </summary>
public sealed class ColorLedEffects(HidppDevice device, byte featureIndex)
{
    public const ushort EffectOff = 0x0000, EffectFixed = 0x0001, EffectCycle = 0x0003, EffectBreathing = 0x000A;

    public async Task<IReadOnlyList<LedZone>> ReadZonesAsync()
    {
        int zoneCount = (await device.CallAsync(featureIndex, 0))[0];
        var zones = new List<LedZone>();
        for (byte z = 0; z < zoneCount; z++)
        {
            var info = await device.CallAsync(featureIndex, 1, z);
            var effects = new List<LedZoneEffect>();
            for (byte e = 0; e < info[3]; e++)
            {
                var r = await device.CallAsync(featureIndex, 2, z, e);
                effects.Add(new LedZoneEffect(e, BigEndian(r, 2), BigEndian(r, 4), BigEndian(r, 6)));
            }
            zones.Add(new LedZone(z, BigEndian(info, 1), effects));
        }
        return zones;
    }

    /// <summary>Claims (or releases) the lighting from the firmware's onboard effects, as G HUB does: [enabled, enabled].</summary>
    public Task SetSoftwareControlAsync(bool enabled)
    {
        byte flag = enabled ? (byte)1 : (byte)0;
        return device.CallAsync(featureIndex, 8, flag, flag);
    }

    /// <summary>Applies an effect to one zone. RAM only (persist byte 0): OpenHub re-applies on connect, sparing the flash.</summary>
    public Task SetZoneEffectAsync(LedZone zone, LightEffect effect)
    {
        var (effectId, payload) = effect switch
        {
            LightEffect.Off when zone.Effects.Any(e => e.EffectId == EffectOff) => (EffectOff, EncodeParams(effect)),
            LightEffect.Off => (EffectFixed, EncodeParams(new LightEffect.Fixed(new Rgb(0, 0, 0)))),
            LightEffect.Fixed => (EffectFixed, EncodeParams(effect)),
            LightEffect.Cycle => (EffectCycle, EncodeParams(effect)),
            LightEffect.Breathing => (EffectBreathing, EncodeParams(effect)),
            _ => throw new NotSupportedException(effect.GetType().Name),
        };
        var slot = zone.Effects.FirstOrDefault(e => e.EffectId == effectId)
            ?? throw new NotSupportedException($"Zone {zone.Index} ({zone.LocationName}) has no effect 0x{effectId:X4}");

        var args = new byte[13];
        args[0] = zone.Index;
        args[1] = slot.Index;
        payload.CopyTo(args, 2);
        return device.CallAsync(featureIndex, 3, args);
    }

    /// <summary>The 10 effect-parameter bytes that follow [zone, effect index].</summary>
    public static byte[] EncodeParams(LightEffect effect)
    {
        var p = new byte[10];
        switch (effect)
        {
            case LightEffect.Fixed(var c) when !c.IsBlack:
                (p[0], p[1], p[2], p[3]) = (c.R, c.G, c.B, 0x02);
                break;
            case LightEffect.Cycle(var period, var brightness):
                (p[5], p[6], p[7]) = ((byte)(period >> 8), (byte)period, Percent(brightness));
                break;
            case LightEffect.Breathing(var c, var period, var brightness):
                (p[0], p[1], p[2], p[3], p[4], p[6]) = (c.R, c.G, c.B, (byte)(period >> 8), (byte)period, Percent(brightness));
                break;
        }
        return p;
    }

    static byte Percent(int value) => (byte)Math.Clamp(value, 1, 100);
    static ushort BigEndian(byte[] b, int at) => (ushort)(b[at] << 8 | b[at + 1]);
}
