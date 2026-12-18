using System.Text.Json.Nodes;
using OpenHub.Core.Profiles;
using OpenHub.Core.Input;
namespace OpenHub.Core.Tests;

public class SuggestionTests
{
    const string Click = """
    {"type":"SEQUENCE","sequence":{"useToggleActions":true,"useDefaultDelay":true,"defaultDelay":50,
     "toggleSequence":{"components":[{"mouse":{"button":{"hidUsage":"1","isDown":true}}},{"delay":{"durationMs":90}},{"mouse":{"button":{"hidUsage":"1"}}}]}}}
    """;
    [Fact]
    public void ConvertOnlyBalancedClick()
    {
        var hint = MacroSuggestion.TryParse("G8", JsonNode.Parse(Click));
        Assert.Equal("click left 50", hint!.Sequence);
        Assert.Throws<InvalidDataException>(() => Binding.Validate([new("Choose key", hint.Mode, hint.Sequence)]));
        Assert.Equal(50, MacroStep.Parse(hint.Sequence).PressMs);
        Assert.Null(MacroSuggestion.TryParse("G8", JsonNode.Parse(Click.Replace("mouse", "keyboard"))));
        Assert.Null(MacroSuggestion.TryParse("G8", JsonNode.Parse(Click.Replace("50", "0"))));
        Assert.Null(MacroSuggestion.TryParse("G8", JsonNode.Parse(Click.Replace("\"isDown\":true", "\"isDown\":false"))));
    }
}
