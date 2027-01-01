using APIAggregator.API.Features.IpGeolocation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.IpGeolocation;

public class IpGeolocationClientTests
{
    [Fact]
    public async Task InvalidIp_NeverReachesTheExternalApi()
    {
        var handler = new RecordingHandler();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ExternalAPIs:IPStack:ApiKey"] = "test-key" })
            .Build();
        var client = new IpGeolocationClient(
            new HttpClient(handler), configuration, NullLogger<IpGeolocationClient>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.GetLocationByIpAsync("8.8.8.8?fields=ip", CancellationToken.None));

        Assert.Equal(0, handler.Calls);
    }

    private class RecordingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        }
    }
}
