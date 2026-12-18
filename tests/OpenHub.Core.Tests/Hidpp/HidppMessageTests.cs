using OpenHub.Core.Hidpp;

namespace OpenHub.Core.Tests.Hidpp;

public class HidppMessageTests
{
    [Fact]
    public void Request_is_a_long_report_with_function_and_swid_packed()
    {
        var bytes = HidppMessage.Request(0xFF, 0x03, function: 0x1, swId: 0xD, [0x22, 0x01]).ToBytes();
        Assert.Equal(20, bytes.Length);
        Assert.Equal(new byte[] { 0x11, 0xFF, 0x03, 0x1D, 0x22, 0x01, 0x00 }, bytes[..7]);
    }

    [Fact]
    public void Request_rejects_invalid_function_or_swid()
    {
        Assert.ThrowsAny<ArgumentException>(() => HidppMessage.Request(0xFF, 0, function: 0x10, swId: 1, []));
        Assert.ThrowsAny<ArgumentException>(() => HidppMessage.Request(0xFF, 0, function: 0, swId: 0, []));
    }

    [Fact]
    public void Parse_reads_short_and_long_reports_and_ignores_trailing_bytes()
    {
        var shortMsg = HidppMessage.TryParse(new byte[] { 0x10, 0x01, 0x8F, 0x00, 0x1D, 0x01, 0x00, 0xAA })!;
        Assert.Equal(0x8F, shortMsg.FeatureIndex);
        Assert.Equal(3, shortMsg.Params.Length);

        var longMsg = HidppMessage.TryParse(HidppMessage.Request(2, 5, 3, 0xD, [9]).ToBytes())!;
        Assert.Equal((2, 5, 3, 0xD, 9), (longMsg.DeviceIndex, longMsg.FeatureIndex, longMsg.Function, longMsg.SwId, longMsg.Params[0]));
        Assert.Equal(16, longMsg.Params.Length);
    }

    [Theory]
    [InlineData(new byte[] { 0x01, 0xFF, 0, 0, 0, 0, 0 })]
    [InlineData(new byte[] { 0x11, 0xFF, 0, 0 })]
    [InlineData(new byte[] { 0x10 })]
    public void Parse_rejects_non_hidpp_or_truncated_reports(byte[] data) => Assert.Null(HidppMessage.TryParse(data));
}
