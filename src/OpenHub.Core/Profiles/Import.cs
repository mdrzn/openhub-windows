using System.Text.Json.Nodes;

namespace OpenHub.Core.Profiles;

public static class Import
{
    static string Text(JsonNode? n) => n?.GetValue<string>() ?? "";
    static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Half-Life 2"] = "hl2.exe",
        ["Fortnite"] = "FortniteClient-Win64-Shipping.exe",
        ["Wallpaper Engine"] = "wallpaper64.exe",
        ["Rocket League"] = "RocketLeague.exe",
        ["Cyberpunk 2077"] = "Cyberpunk2077.exe",
        ["Beat Saber"] = "Beat Saber.exe"
    };
    static readonly Dictionary<string, string> Lights = new()
    {
        ["g502hero"] = "G502",
        ["g560"] = "G560",
        ["g512"] = "G512",
        ["g513"] = "G512",
        ["g733"] = "G733"
    };

    // Only translate a narrow set of click gestures, stored as inactive suggestions.
    public static Catalog Parse(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new InvalidDataException();
        var cards = (root["cards"]?["cards"]?.AsArray() ?? throw new InvalidDataException())
            .OfType<JsonObject>().ToDictionary(c => Text(c["id"]));
        var apps = (root["applications"]?["applications"]?.AsArray() ?? throw new InvalidDataException())
            .OfType<JsonObject>().ToDictionary(a => Text(a["applicationId"]));
        List<Profile> profiles = [];
        bool desktop = false;
        foreach (var p in (root["profiles"]?["profiles"]?.AsArray() ?? throw new InvalidDataException()).OfType<JsonObject>())
        {
            if (p["activeForApplication"]?.GetValue<bool>() == false ||
                !apps.TryGetValue(Text(p["applicationId"]), out var app)) continue;
            var name = Text(app["name"]);
            bool main = name == "APPLICATION_NAME_DESKTOP";
            var exe = Text(app["applicationPath"]).Replace('\\', '/').Split('/').Last();
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = Known.GetValueOrDefault(name, "");
            List<string> warnings = [];
            List<MacroSuggestion> suggestions = [];
            List<Zone> zones = [];
            int dpi = 0, rate = 0;
            int[] levels = [];
            bool g9 = false;
            if (!main && exe == "") warnings.Add("Select an executable to enable switching.");
            foreach (var a in (p["assignments"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
            {
                var slot = Text(a["slotId"]);
                var card = cards.GetValueOrDefault(Text(a["cardId"]));
                if (slot == "g502hero_g6_m1" && Text(a["cardId"]) == "0f82f693-5b78-4cf5-867e-030100000000")
                    suggestions.Add(new("G6", "Once", "PlayPause"));
                if (slot == "g502hero_g9_m1" && Text(a["cardId"]) == "0f82f693-5b78-4cf5-867e-090100000000")
                    g9 = true;
                if (slot == "g502hero_mouse_settings")
                {
                    var m = card?["mouseSettings"];
                    if (m?["dpiTable"]?["levels"] is JsonArray values && values.Count is >= 2 and <= 5)
                        levels = values.Select(v => v is JsonValue j && j.TryGetValue<int>(out int n) ? n : 0).ToArray();
                    dpi = m?["dpiTable"]?["activeDpi"]?.GetValue<int>() ?? 0;
                    rate = m?["reportRate"]?["value"]?.GetValue<int>() ?? 0;
                }
                if (slot.StartsWith("g502hero_g") && (card != null || Text(a["cardId"]).StartsWith("ffffffff-", StringComparison.OrdinalIgnoreCase)))
                {
                    var button = slot.Split('_')[1].ToUpperInvariant();
                    if (MacroSuggestion.TryParse(button, card?["macro"]) is { } suggestion)
                    {
                        suggestions.Add(suggestion);
                        warnings.Add($"{button} click sequence available for review in Shortcuts.");
                    }
                    else warnings.Add($"{button} binding needs review. No actions imported.");
                }
                if (!slot.EndsWith("_lighting_setting_firmware") || !Lights.TryGetValue(slot.Split('_')[0], out var model)
                    || card?["firmwareLightingSettings"]?["effects"] is not JsonArray effects) continue;
                foreach (var e in effects.OfType<JsonObject>())
                {
                    int index = Text(e["zoneType"]) switch
                    {
                        "ZONE_PRIMARY" or "ZONE_ONE" or "ZONE_TOP" => 0,
                        "ZONE_BRANDING" or "ZONE_TWO" or "ZONE_BOTTOM" => 1,
                        "ZONE_THREE" => 2,
                        "ZONE_FOUR" => 3,
                        _ => -1
                    };
                    string mode = Text(e["id"]) switch
                    {
                        "FIXED" => "Fixed",
                        "CYCLE" => "Cycle",
                        "OFF" => "Off",
                        "BREATHING" => "Breathing",
                        _ => ""
                    };
                    if (index < 0 || mode == "" || zones.Any(z => z.Device == model && z.Index == index))
                    { warnings.Add($"{model} lighting needs review."); continue; }
                    var opt = e[mode.ToLowerInvariant() + "Params"];
                    string color = "#00DDAA";
                    if (mode is "Fixed" or "Breathing")
                    {
                        var c = opt?["color"];
                        if (c?["rgba"] is JsonObject rgba)
                        {
                            int Channel(string k) => (int)Math.Round(Math.Clamp(rgba[k]?.GetValue<double>() ?? 0, 0, 1) * 255);
                            color = $"#{Channel("red"):X2}{Channel("green"):X2}{Channel("blue"):X2}";
                        }
                        else if (c?["hex"] != null) color = Text(c["hex"]);
                        else { warnings.Add($"{model} colour missing."); continue; }
                    }
                    zones.Add(new Zone(model, index, mode, color, opt?["periodInMs"]?.GetValue<int>() ?? 5000,
                        Math.Clamp((int)Math.Round((opt?["intensity"]?.GetValue<double>() ?? 1) * 100), 1, 100)));
                }
            }
            // Offer an explicit alternative for G9 using this profile's own levels.
            if (g9 && levels.Length >= 2 && levels.Distinct().Count() == levels.Length &&
                levels.All(n => n is >= 100 and <= 25600 && n % 50 == 0))
                suggestions.Add(new("G9", "Once", "CycleDpi " + string.Join(" ", levels)));
            var profile = new Profile(main ? "Desktop" : name, main ? "" : exe, dpi, rate,
                zones.OrderBy(z => z.Device).ThenBy(z => z.Index).ToArray(), warnings.ToArray())
            { Suggestions = suggestions.ToArray() };
            if (main) { profiles.Insert(0, profile); desktop = true; } else profiles.Add(profile);
        }
        if (!desktop) throw new InvalidDataException("No active desktop profile.");
        var catalog = new Catalog(profiles.ToArray(), root["profiles/auto_switching/enabled"]?.GetValue<bool>() ?? true);
        catalog.Validate();
        return catalog;
    }
}
