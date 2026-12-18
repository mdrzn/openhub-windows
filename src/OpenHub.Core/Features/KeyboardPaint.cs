using OpenHub.Core.Hidpp;
using System.Buffers.Binary;

namespace OpenHub.Core.Features;

public record KeyTile(byte Usage, string Caption, int Row, int Column);

public static class KeyboardLayout
{
    // ISO geometry. Punctuation labels are for orientation; protocol ids are physical USB usages.
    static readonly string[] Rows =
    [
        "29:Esc - 3A:F1 3B:F2 3C:F3 3D:F4 3E:F5 3F:F6 40:F7 41:F8 42:F9 43:F10 44:F11 45:F12 - 46:Prt 47:Scr 48:Pause",
        "35:~ 1E:1 1F:2 20:3 21:4 22:5 23:6 24:7 25:8 26:9 27:0 2D:- 2E:= 2A:Back - 49:Ins 4A:Home 4B:PgUp - 53:Num 54:/ 55:* 56:-",
        "2B:Tab 14:Q 1A:W 08:E 15:R 17:T 1C:Y 18:U 0C:I 12:O 13:P 2F:[ 30:] 28:Enter - 4C:Del 4D:End 4E:PgDn - 5F:7 60:8 61:9 57:+",
        "39:Caps 04:A 16:S 07:D 09:F 0A:G 0B:H 0D:J 0E:K 0F:L 33:; 34:' 32:# - - - - - - 5C:4 5D:5 5E:6",
        "E1:Shift 64:< 1D:Z 1B:X 06:C 19:V 05:B 11:N 10:M 36:, 37:. 38:/ - E5:Shift - - 52:↑ - - 59:1 5A:2 5B:3 58:Ent",
        "E0:Ctrl E3:Win E2:Alt - - - 2C:Space - - - E6:Alt E7:Win 65:Menu E4:Ctrl - 50:← 51:↓ 4F:→ - 62:0 - 63:."
    ];
    public static readonly KeyTile[] Keys = Rows.SelectMany((row, r) => row.Split(' ')
        .Select((s, c) => (s, c)).Where(v => v.s != "-")
        .Select(v => new KeyTile(Convert.ToByte(v.s[..2], 16), v.s[3..], r, v.c))).ToArray();
}

public sealed record KeyPaint(string Base, Dictionary<byte, string> Overrides, bool Wave = false, int Period = 5000, int Brightness = 60)
{
    public void Validate()
    {
        Rgb.Parse(Base);
        if (Overrides == null || Brightness is < 1 or > 100 || Period is < 1000 or > 60000) throw new InvalidDataException("Invalid keyboard animation");
        foreach (var (id, color) in Overrides)
        {
            if (!KeyboardLayout.Keys.Any(k => k.Usage == id)) throw new InvalidDataException("Unsupported keyboard usage");
            Rgb.Parse(color);
        }
    }

    public Dictionary<byte, Rgb> Frame(long milliseconds)
    {
        var background = Rgb.Parse(Base);
        return KeyboardLayout.Keys.ToDictionary(k => k.Usage, k => Overrides.TryGetValue(k.Usage, out var hex)
            ? Rgb.Parse(hex) : Wave ? Spectrum(milliseconds / (double)Period - k.Column / 23.0, Brightness) : background);
    }

    public static Rgb Spectrum(double phase, int brightness)
    {
        byte Channel(double shift)
        {
            double p = phase + shift;
            return (byte)Math.Round(Math.Clamp(Math.Abs((p - Math.Floor(p)) * 6 - 3) - 1, 0, 1) * 255 * brightness / 100.0);
        }
        return new(Channel(0), Channel(2.0 / 3), Channel(1.0 / 3));
    }
}

public sealed class PerKeyLights(HidppDevice dev, byte index)
{
    public static IEnumerable<byte[]> Pack(IReadOnlyDictionary<byte, Rgb> keys)
    {
        foreach (var block in keys.OrderBy(pair => pair.Key).Chunk(14))
        {
            byte[] data = new byte[60];
            data[1] = 1; data[3] = (byte)block.Length;
            int pos = 4;
            foreach (var (key, rgb) in block)
            {
                if (key == 0) throw new InvalidDataException("Empty key");
                data[pos++] = key; data[pos++] = rgb.R; data[pos++] = rgb.G; data[pos++] = rgb.B;
            }
            yield return data;
        }
    }

    public async Task<Dictionary<byte, Rgb>> Read()
    {
        var info = await dev.CallAsync(index, 1, 0, 1);
        int count = BinaryPrimitives.ReadUInt16BigEndian(info);
        if (count is < 1 or > 224) throw new InvalidDataException("Bad key count");
        Dictionary<byte, Rgb> result = [];
        for (int start = 0; start < count; start += 14)
        {
            var response = await dev.CallAsync(index, 2, 0, 1, 0, (byte)start, 0);
            if (response.Length != 60 || response[1] != 1 || response[3] != start) throw new InvalidDataException("Bad key data");
            for (int i = 4; i < 60; i += 4)
                if (response[i] != 0) result[response[i]] = new(response[i + 1], response[i + 2], response[i + 3]);
        }
        return result;
    }

    public async Task Write(IReadOnlyDictionary<byte, Rgb> keys, Action guard)
    {
        if (keys.Count == 0) return;
        foreach (var data in Pack(keys))
        {
            guard();
            await dev.SendKeyboardFrameAsync(index, data);
        }
        guard();
        await dev.CallAsync(index, 5);
    }
}
