using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Tests.Hidpp;

public class FeatureMapTests
{
    static FeatureMap Map() => new([
        new FeatureInfo(0, 0x0000, 0, 0),
        new FeatureInfo(1, 0x0001, 0, 1),
        new FeatureInfo(5, 0x2201, 0, 2),
        new FeatureInfo(9, 0x00D0, 0x40, 3),
    ]);

    [Fact]
    public void Resolves_index_of_supported_feature() => Assert.Equal(5, Map().IndexOf(FeatureIds.AdjustableDpi));

    [Fact]
    public void Missing_feature_is_not_supported()
    {
        Assert.False(Map().Has(FeatureIds.ReportRate));
        Assert.Throws<NotSupportedException>(() => Map().IndexOf(FeatureIds.ReportRate));
    }

    [Theory]
    [InlineData((ushort)0x00D0)]
    [InlineData((ushort)0x00C2)]
    [InlineData((ushort)0x1E00)]
    public void Firmware_level_features_are_never_resolvable(ushort id)
    {
        Assert.True(FeatureIds.IsDenied(id));
        Assert.False(Map().Has(id));
        Assert.Throws<InvalidOperationException>(() => Map().IndexOf(id));
    }

    [Fact]
    public void Names_known_and_unknown_features()
    {
        Assert.Equal("AdjustableDpi", FeatureIds.NameOf(0x2201));
        Assert.Equal("Unknown_ABCD", FeatureIds.NameOf(0xABCD));
        Assert.True(new FeatureInfo(9, 0x00D0, 0x40, 3).IsHidden);
    }
}
