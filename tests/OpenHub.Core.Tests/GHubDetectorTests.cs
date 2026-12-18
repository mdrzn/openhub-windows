namespace OpenHub.Core.Tests;

public class GHubDetectorTests
{
    [Fact]
    public void Detects_the_g_hub_agent_process_by_name()
    {
        var asked = new List<string>();
        var detector = new GHubDetector(name => { asked.Add(name); return name == "lghub_agent"; });
        Assert.True(detector.IsRunning);
        Assert.Equal(["lghub_agent"], asked);
        Assert.False(new GHubDetector(_ => false).IsRunning);
    }
}
