using System.Net;
using System.Text;
using APIAggregator.API.Features.Earthquakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Earthquakes;

public class EarthquakesApiClientTests
{
    [Fact]
    public async Task Earthquake_IsMappedToFilterableItem()
    {
        var result = await GetAsync(HttpStatusCode.OK, """
            {"features":[{"properties":{"mag":4.6,"place":"20 km S of Athens, Greece","time":1767225600000,"url":"https://test/1","sig":326}}]}
            """);

        var expected = new EarthquakeDto(
            "20 km S of Athens, Greece", 4.6, "https://test/1",
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "Light", 326);
        Assert.Equal(expected, ((List<EarthquakeDto>)result!).Single());
    }

    [Fact]
    public async Task NoEarthquakes_ReturnsEmptyList()
    {
        var result = await GetAsync(HttpStatusCode.OK, """{"features":[]}""");

        Assert.Equal(0, ((List<EarthquakeDto>)result!).Count);
    }

    [Fact]
    public async Task FailedRequest_ReturnsNull()
    {
        Assert.Null(await GetAsync(HttpStatusCode.ServiceUnavailable, ""));
    }

    [Theory]
    [InlineData(2.5, "Minor")]
    [InlineData(4.0, "Light")]
    [InlineData(5.0, "Moderate")]
    [InlineData(6.0, "Strong")]
    [InlineData(null, null)]
    public void Category_DependsOnMagnitude(double? magnitude, string? expected)
    {
        Assert.Equal(expected, EarthquakesApiClient.ToCategory(magnitude));
    }

    private static Task<object?> GetAsync(HttpStatusCode status, string body)
    {
        var http = new HttpClient(new FixedResponse(status, body)) { BaseAddress = new Uri("https://test/") };
        var client = new EarthquakesApiClient(http, NullLogger<EarthquakesApiClient>.Instance);

        return client.GetDataAsync(37.98, 23.73, CancellationToken.None);
    }

    private class FixedResponse(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }
}
