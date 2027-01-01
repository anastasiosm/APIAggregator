using System.Net;
using APIAggregator.API.Features.Statistics;
using APIAggregator.API.Infrastructure.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Polly.CircuitBreaker;

namespace APIAggregator.API.Tests.Infrastructure.Http;

public class HttpResilienceTests
{
    private readonly FakeApi _api = new();
    private readonly HttpClient _client;

    public HttpResilienceTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IStatisticsService, StatisticsService>();
        services.AddResilientHttpClientWithStats<TestClient>("https://test/", "Test", options =>
        {
            // Same rules as in production, without the waiting
            options.Retry.Delay = TimeSpan.FromMilliseconds(1);
            options.AttemptTimeout.Timeout = TimeSpan.FromMilliseconds(200);
        });
        services.Configure<HttpClientFactoryOptions>(nameof(TestClient), options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _api));

        _client = services.BuildServiceProvider().GetRequiredService<TestClient>().Http;
    }

    [Fact]
    public async Task OneFailedRequest_DoesNotBlockTheNextOne()
    {
        _api.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        await _client.GetAsync("");
        Assert.Equal(4, _api.Calls);

        _api.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        var response = await _client.GetAsync("");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedErrors_OpenTheCircuit()
    {
        _api.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await AssertCircuitOpensAsync();
    }

    [Fact]
    public async Task RepeatedTimeouts_OpenTheCircuit()
    {
        _api.Respond = async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        };

        await AssertCircuitOpensAsync();
    }

    private async Task AssertCircuitOpensAsync()
    {
        for (var i = 0; i < 4; i++)
        {
            try
            {
                await _client.GetAsync("");
            }
            catch (Exception)
            {
                // Expected while the API is failing
            }
        }

        var callsBefore = _api.Calls;

        await Assert.ThrowsAsync<BrokenCircuitException>(() => _client.GetAsync(""));
        Assert.Equal(callsBefore, _api.Calls);
    }

    private class TestClient(HttpClient http)
    {
        public HttpClient Http { get; } = http;
    }

    private class FakeApi : HttpMessageHandler
    {
        public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } = null!;

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Respond(cancellationToken);
        }
    }
}
