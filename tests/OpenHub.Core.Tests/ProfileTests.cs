using OpenHub.Core.Profiles;

namespace OpenHub.Core.Tests;

public class ProfileTests
{
    const string Json = """
    {
      "applications":{"applications":[{"applicationId":"x","name":"Half-Life 2"},{"applicationId":"main","name":"APPLICATION_NAME_DESKTOP"}]},
      "profiles":{"profiles":[
        {"applicationId":"x","assignments":[{"slotId":"g502hero_g8_m1","cardId":"macro"}]},
        {"applicationId":"main","activeForApplication":true,"assignments":[
          {"slotId":"g502hero_mouse_settings","cardId":"mouse"},
          {"slotId":"g513_lighting_setting_firmware","cardId":"led"}]},
        {"applicationId":"x","activeForApplication":false}]},
      "cards":{"cards":[
        {"id":"mouse","mouseSettings":{"dpiTable":{"activeDpi":1400},"reportRate":{"value":1000}}},
        {"id":"macro","macro":{"private":"DO_NOT_IMPORT"}},
        {"id":"led","firmwareLightingSettings":{"effects":[{"zoneType":"ZONE_PRIMARY","id":"FIXED","fixedParams":{"color":{"rgba":{"blue":1,"green":0.86}}}}]}}
      ]}
    }
    """;

    [Fact]
    public void ImportDesktopAndKeyboard()
    {
        var c = Import.Parse(Json);
        Assert.Equal(2, c.Profiles.Length);
        var p = c.Select("other.exe");
        Assert.Equal("Desktop", p.Name);
        Assert.Equal(1400, p.Dpi);
        Assert.Equal(1000, p.Hz);
        Assert.Equal(new Zone("G512", 0, "Fixed", "#00DBFF"), Assert.Single(p.Zones));
    }

    [Fact]
    public void ExactNameAndToggle()
    {
        var c = Import.Parse(Json);
        Assert.Equal("Half-Life 2", c.Select("HL2.EXE").Name);
        Assert.Equal("Desktop", c.Select("malicious-hl2.exe").Name);
        Assert.Equal("Desktop", (c with { AutoSwitch = false }).Select("hl2.exe").Name);
        Assert.Single(c.Profiles[1].Warnings);
    }

    [Fact]
    public void AtomicBackupAndPrivacy()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "profiles.json");
            var c = Import.Parse(Json);
            c.Save(path);
            (c with { AutoSwitch = false }).Save(path);
            Assert.False(Catalog.Load(path).AutoSwitch);
            Assert.True(Catalog.Load(path + ".bak").AutoSwitch);
            Assert.DoesNotContain("DO_NOT_IMPORT", File.ReadAllText(path));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData("G502", 2, "Off")]
    [InlineData("G512", 1, "Fixed")]
    [InlineData("G560", 4, "Off")]
    [InlineData("G733", 0, "Unsupported")]
    [InlineData("Other", 0, "Off")]
    public void InvalidLighting(string model, int index, string mode)
    {
        var p = Import.Parse(Json).Profiles[0] with { Zones = [new(model, index, mode)] };
        Assert.Throws<InvalidDataException>(() => new Catalog([p]).Validate());
    }

    [Fact]
    public void NoDesktopRejected() =>
        Assert.Throws<InvalidDataException>(() => Import.Parse(Json.Replace("APPLICATION_NAME_DESKTOP", "unknown")));

    [Fact]
    public void DuplicateProgramsRejected()
    {
        var c = Import.Parse(Json);
        Assert.Throws<InvalidDataException>(() => new Catalog([.. c.Profiles, c.Profiles[1]]).Validate());
    }

    [Fact]
    public void MouseActionsRequireReview()
    {
        var input = Json.Replace("1400}", """1400,"levels":[1400,2400,3200,6400]}""")
            .Replace("""{"slotId":"g502hero_mouse_settings" """.Trim(), """
                {"slotId":"g502hero_g6_m1","cardId":"0f82f693-5b78-4cf5-867e-030100000000"},
                {"slotId":"g502hero_g9_m1","cardId":"0f82f693-5b78-4cf5-867e-090100000000"},
                {"slotId":"g502hero_mouse_settings"
                """);
        var p = Import.Parse(input).Profiles[0];
        Assert.Empty(p.Bindings);
        Assert.Equal("PlayPause", p.Suggestions.Single(s => s.Label == "G6").Sequence);
        var b = new OpenHub.Core.Input.Binding("G502 bit 8", "Once", p.Suggestions.Single(s => s.Label == "G9").Sequence);
        Assert.Equal(new[]{1400,2400,3200,6400}, b.DpiLevels());
        Assert.Throws<InvalidDataException>(() => (b with { Mode = "Repeat" }).Compile());
        Assert.Throws<InvalidDataException>(() => (b with { Sequence = "CycleDpi 1400 1400" }).Compile());
    }

    [Fact]
    public void FilterImportsKeepsDesktopAndOnlySelectedApps()
    {
        var original = Import.Parse(Json);
        var desktop = original.FilterApplications([]);
        Assert.Single(desktop.Profiles);
        Assert.Equal("Desktop", desktop.Select("hl2.exe").Name);
        var filtered = original.FilterApplications([" HL2.EXE ", "hl2.exe"]);
        Assert.Equal("Half-Life 2", filtered.Select("hl2.exe").Name);
        Assert.Equal(2, original.Profiles.Length);
    }
}
