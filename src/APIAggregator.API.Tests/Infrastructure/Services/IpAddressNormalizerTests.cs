using APIAggregator.API.Infrastructure.Services;

namespace APIAggregator.API.Tests.Infrastructure.Services;

public class IpAddressNormalizerTests
{
    [Theory]
    [InlineData("8.8.8.8", "8.8.8.8")]
    [InlineData("2001:4860:4860:0:0:0:0:8888", "2001:4860:4860::8888")]
    [InlineData("::ffff:8.8.8.8", "8.8.8.8")]
    public void ValidAddress_IsNormalized(string input, string expected)
    {
        var valid = IpAddressNormalizer.TryNormalize(input, out var normalized);

        Assert.True(valid);
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("1")]
    [InlineData("8.8.8")]
    [InlineData("8.8.8.8?fields=ip")]
    [InlineData("8.8.8.8,1.1.1.1")]
    [InlineData("../other")]
    [InlineData("fe80::1%eth0")]
    public void AnythingElse_IsRejected(string? input)
    {
        Assert.False(IpAddressNormalizer.TryNormalize(input, out _));
    }
}
