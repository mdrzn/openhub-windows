using OpenHub.Core.Features;

namespace OpenHub.Core.Tests;
public class BassPlanTests
{
    [Theory]
    [InlineData(8,59,25)]
    [InlineData(9,0,66)]
    [InlineData(22,59,66)]
    [InlineData(23,0,25)]
    public void SwitchesAtLocalBoundaries(int hour,int minute,int expected)
        =>Assert.Equal(expected,new BassPlan(66,25).At(new(hour,minute)));

    [Fact]
    public void RejectsInvalidLevelEvenForInactivePeriod()
        =>Assert.Throws<InvalidDataException>(()=>new BassPlan(101,35).At(new(3,0)));

    [Fact]
    public void MissingNightIsNotZero()
        =>Assert.Throws<System.Text.Json.JsonException>(()=>System.Text.Json.JsonSerializer.Deserialize<BassPlan>("{\"Day\":70}"));
}
