using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Features.IpGeolocation;
using APIAggregator.API.Infrastructure.Caching;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Aggregation;

public class AggregationFallbackTests
{
    private readonly FakeAggregationService _inner = new();
    private readonly FakeCache _cache = new();
    private readonly CachedAggregationService _service;

    public AggregationFallbackTests()
    {
        _service = new CachedAggregationService(_inner, _cache, NullLogger<CachedAggregationService>.Instance);
    }

    [Fact]
    public async Task CompleteResult_IsCachedForFiveMinutes()
    {
        await GetAsync(weather: "sunny", air: "good");
        _cache.Advance(TimeSpan.FromMinutes(4));

        var result = await GetAsync(weather: "rain", air: "good");

        Assert.Equal("sunny", (string)result.Data["Weather"]!);
        Assert.Null(result.StaleData);
    }

    [Fact]
    public async Task FailedProvider_ReturnsItsLastValueMarkedAsStale()
    {
        await GetAsync(weather: "sunny", air: "good");
        _cache.Advance(TimeSpan.FromMinutes(6));

        var result = await GetAsync(weather: null, air: "poor");

        Assert.Equal("sunny", (string)result.Data["Weather"]!);
        Assert.Equal("poor", (string)result.Data["AirQuality"]!);
        Assert.Equal("Weather", string.Join(",", result.StaleData!));
    }

    [Fact]
    public async Task FailedProvider_IsTriedAgainAfterThirtySeconds()
    {
        await GetAsync(weather: null, air: "good");
        _cache.Advance(TimeSpan.FromSeconds(31));

        var result = await GetAsync(weather: "rain", air: "good");

        Assert.Equal("rain", (string)result.Data["Weather"]!);
        Assert.Null(result.StaleData);
    }

    [Fact]
    public async Task FailedProviderWithoutEarlierValue_ReturnsNull()
    {
        var result = await GetAsync(weather: null, air: "good");

        Assert.Null(result.Data["Weather"]);
        Assert.Null(result.StaleData);
    }

    [Fact]
    public async Task UnavailableLocation_ReturnsLastResultMarkedAsStale()
    {
        await GetAsync(weather: "sunny", air: "good");
        _cache.Advance(TimeSpan.FromMinutes(6));
        _inner.LocationFails = true;

        var result = await _service.GetAggregatedData("8.8.8.8");

        Assert.Equal("sunny", (string)result.Data["Weather"]!);
        Assert.Equal("Weather,AirQuality", string.Join(",", result.StaleData!));
    }

    [Fact]
    public async Task UnavailableLocation_WithoutRecentResult_Throws()
    {
        await GetAsync(weather: "sunny", air: "good");
        _cache.Advance(TimeSpan.FromMinutes(61));
        _inner.LocationFails = true;

        await Assert.ThrowsAsync<LocationUnavailableException>(() => _service.GetAggregatedData("8.8.8.8"));
    }

    private Task<AggregatedItemDto> GetAsync(object? weather, object? air)
    {
        _inner.Data = new() { ["Weather"] = weather, ["AirQuality"] = air };
        return _service.GetAggregatedData("8.8.8.8");
    }

    private class FakeCache : IDistributedCacheService
    {
        private readonly Dictionary<string, (object? Value, TimeSpan ExpiresAt)> _entries = new();
        private TimeSpan _now;

        public void Advance(TimeSpan time) => _now += time;

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(_entries.TryGetValue(key, out var entry) && entry.ExpiresAt > _now
                ? (T?)entry.Value
                : default);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            _entries[key] = (value, _now + expiration!.Value);
            return Task.CompletedTask;
        }
    }

    private class FakeAggregationService : IAggregationService
    {
        public Dictionary<string, object?> Data { get; set; } = new();

        public bool LocationFails { get; set; }

        public Task<AggregatedItemDto> GetAggregatedData(
            string ip,
            string? category = null,
            SortField? sortBy = null,
            bool descending = false,
            CancellationToken cancellationToken = default) =>
            LocationFails
                ? throw new LocationUnavailableException()
                : Task.FromResult(new AggregatedItemDto("Athens", "Greece", 37.98, 23.73, Data));
    }
}
