using System.Text.Json.Nodes;

namespace OpenHub.Core.Profiles;

// A suggested binding never has a trigger. The user must identify a button and assign it.
public record MacroSuggestion(string Label, string Mode, string Sequence)
{
    public static MacroSuggestion? TryParse(string label, JsonNode? macro)
    {
        if (macro?["type"]?.ToString() != "SEQUENCE" || macro["sequence"] is not JsonObject seq) return null;
        if (seq["useToggleActions"]?.GetValue<bool>() != true || seq["toggleSequence"]?["components"] is not JsonArray list
            || list.Count is < 3 or > 80) return null;
        foreach (var k in new[] { "simpleSequence", "pressSequence", "heldSequence", "releaseSequence" })
            if (seq[k]?["components"] is JsonArray { Count: > 0 }) return null;
        int? Delay(JsonNode? n)
        {
            if (n?["delay"] == null) return null;
            return (seq["useDefaultDelay"]?.GetValue<bool>() == true ? seq["defaultDelay"] : n["delay"]?["durationMs"])?.GetValue<int>();
        }
        List<string> steps = [];
        for (int i = 0; i < list.Count; i += 4)
        {
            if (i + 2 >= list.Count) return null;
            var press = list[i]?["mouse"]?["button"];
            var up = list[i + 2]?["mouse"]?["button"];
            string? usage = press?["hidUsage"]?.ToString();
            if (press?["isDown"]?.GetValue<bool>() != true || up?["isDown"]?.GetValue<bool>() == true ||
                usage != up?["hidUsage"]?.ToString() || Delay(list[i + 1]) is not int hold || hold is < 10 or > 2000) return null;
            var name = usage switch { "1" => "left", "2" => "right", "3" => "middle", _ => null };
            if (name == null) return null;
            steps.Add($"click {name} {hold}");
            if (i + 3 < list.Count)
            {
                if (Delay(list[i + 3]) is not int gap || gap is < 10 or > 10000) return null;
                steps.Add($"wait {gap}");
            }
        }
        return new(label, "Toggle", string.Join("; ", steps));
    }
}
