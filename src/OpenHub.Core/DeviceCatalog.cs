namespace OpenHub.Core;

// Only reviewed adapters belong here. HID++ discovery never grants write access.
public sealed record DeviceDefinition(string Model, int ProductId, int Zones, string Title, string Artwork, string Glyph);

public static class DeviceCatalog
{
    public const int G502=0xC08B, G512=0xC33C, G560=0x0A78, G733=0x0B1F, C920=0x082D;
    public static IReadOnlyList<DeviceDefinition> All { get; } = Array.AsReadOnly<DeviceDefinition>([
        new("G502", G502, 2, "G502 HERO", "core_assets/thumbnails/g502_hero.png", "\uE962"),
        new("G512", G512, 1, "G512", "g513_italian/front_ext3.png", "\uE765"),
        new("G560", G560, 4, "G560", "g560/front.png", "\uE767"),
        new("G733", G733, 2, "G733", "g733_0b1f/front_black.png", "\uE7F6"),
        new("C920", C920, 0, "C920", "c920/front.webp", "\uE722")
    ]);
    public static DeviceDefinition? Find(int pid) => All.FirstOrDefault(d => d.ProductId == pid);
    public static int Zones(string model) => All.FirstOrDefault(d => d.Model == model)?.Zones ?? 0;
}
