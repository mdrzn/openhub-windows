using OpenHub.Core.Features;
using OpenHub.Core.Input;
using System.Text.Json;

namespace OpenHub.Core.Profiles;

public record Zone(string Device, int Index, string Mode, string Color = "#00DDAA", int Period = 5000, int Brightness = 100)
{
    public LightEffect Effect()
    {
        if (Brightness is < 1 or > 100 || Period is < 100 or > 65535)
            throw new InvalidDataException("Invalid period or brightness.");
        return Mode switch
        {
            "Off" => new LightEffect.Off(),
            "Fixed" => new LightEffect.Fixed(Rgb.Parse(Color)),
            "Cycle" => new LightEffect.Cycle(Period, Brightness),
            "Breathing" => new LightEffect.Breathing(Rgb.Parse(Color), Period, Brightness),
            _ => throw new InvalidDataException("Unknown lighting effect.")
        };
    }
}

public record Profile(string Name, string Exe, int Dpi, int Hz, Zone[] Zones, string[] Warnings)
{
    public MacroSuggestion[] Suggestions { get; init; } = [];
    public Binding[] Bindings { get; init; } = [];
    public KeyPaint? Keyboard { get; init; }
    public override string ToString() => Name;
}

public record Catalog(Profile[] Profiles, bool AutoSwitch = true)
{
    public Catalog FilterApplications(IEnumerable<string> executables)
    {
        var allow = executables.Select(x => x.Trim()).Where(x => x.Length != 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return this with { Profiles = [Profiles[0], .. Profiles.Skip(1).Where(p => allow.Contains(p.Exe))] };
    }

    public Profile Select(string executable) =>
        AutoSwitch && !string.IsNullOrWhiteSpace(executable)
        ? Profiles.Skip(1).FirstOrDefault(p => p.Exe.Equals(executable, StringComparison.OrdinalIgnoreCase)) ?? Profiles[0]
        : Profiles[0];

    public void Validate()
    {
        if (Profiles is not { Length: > 0 } || Profiles[0].Exe != "")
            throw new InvalidDataException("The first profile must be Desktop.");
        HashSet<string> apps = new(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.Zones == null || p.Warnings == null ||
                p.Dpi is < 0 or > 65535 || p.Hz is not (0 or 125 or 250 or 500 or 1000))
                throw new InvalidDataException("Invalid profile or polling rate.");
            if (p.Exe != "" && (!p.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                || p.Exe.IndexOfAny(['\\', '/', ':']) >= 0 || !apps.Add(p.Exe)))
                throw new InvalidDataException("Use a unique executable name, e.g. editor.exe.");
            p.Keyboard?.Validate();
            Binding.Validate(p.Bindings);
            HashSet<(string, int)> ids = [];
            foreach (var z in p.Zones)
            {
                int count = z.Device switch { "G560" => 4, "G512" => 1, "G502" or "G733" => 2, _ => 0 };
                if (z.Index < 0 || z.Index >= count || !ids.Add((z.Device, z.Index)))
                    throw new InvalidDataException("Invalid or repeated lighting zone.");
                Rgb.Parse(z.Color);
                if (z.Mode != "Unchanged") z.Effect();
            }
        }
    }

    public static Catalog Load(string path)
    {
        var c = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(path)) ?? throw new InvalidDataException();
        c.Validate();
        return c;
    }

    public void Save(string path)
    {
        Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}
