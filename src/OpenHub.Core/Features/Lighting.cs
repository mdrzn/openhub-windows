using System.Globalization;

namespace OpenHub.Core.Features;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public bool IsBlack => R == 0 && G == 0 && B == 0;

    public static Rgb Parse(string hex)
    {
        var s = hex.TrimStart('#');
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
            throw new FormatException($"Not an RGB hex colour: {hex}");
        return new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>A lighting effect as the user picks it; devices map it to their own effect list.</summary>
public abstract record LightEffect
{
    public sealed record Off : LightEffect;
    public sealed record Fixed(Rgb Color) : LightEffect;
    public sealed record Cycle(int PeriodMs, int Brightness) : LightEffect;
    public sealed record Breathing(Rgb Color, int PeriodMs, int Brightness) : LightEffect;
}
