namespace OpenHub.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void Core_assembly_loads() => Assert.Equal("OpenHub.Core", typeof(OpenHub.Core.Hidpp.HidppReport).Assembly.GetName().Name);
}
