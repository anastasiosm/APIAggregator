using System.Net;
using System.Net.Http.Headers;
using APIAggregator.API.Tests.Infrastructure.Authentication;
using Microsoft.AspNetCore.Hosting;

namespace APIAggregator.API.Tests.Infrastructure.RateLimiting;

public class RateLimitingTests : IDisposable
{
    private readonly AuthenticationTests.ApiFactory _factory = new();
    private readonly HttpClient _client;

    public RateLimitingTests()
    {
        _client = _factory
            .WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:RequestsPerMinute", "2"))
            .CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task OverTheLimit_Returns429WithRetryAfter()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("user-a")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("user-a")).StatusCode);

        var response = await SendAsync("user-a");

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.InRange(response.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task EachUser_HasTheirOwnLimit()
    {
        for (var i = 0; i < 3; i++)
            await SendAsync("user-a");

        Assert.Equal(HttpStatusCode.OK, (await SendAsync("user-b")).StatusCode);
    }

    [Fact]
    public async Task RequestsWithoutToken_AreAlsoLimited()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(user: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(user: null)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(user: null)).StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(string? user)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/aggregation?ip=8.8.8.8");
        if (user != null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", AuthenticationTests.CreateToken("aggregation.read", user: user));
        }

        return await _client.SendAsync(request);
    }
}
