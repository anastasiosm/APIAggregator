using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Infrastructure.Caching;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Aggregation;

public class CacheDurationTests
{
    [Fact]
    public async Task CompleteResult_IsCachedForFiveMinutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(5), await GetCacheDurationAsync(weather: "sunny"));
    }

    [Fact]
    public async Task ResultWithAFailedProvider_IsCachedForThirtySeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), await GetCacheDurationAsync(weather: null));
    }

    private static async Task<TimeSpan?> GetCacheDurationAsync(object? weather)
    {
        var cache = new RecordingCache();
        var service = new CachedAggregationService(
            new FixedAggregationService(new() { ["Weather"] = weather, ["AirQuality"] = "good" }),
            cache,
            NullLogger<CachedAggregationService>.Instance);

        await service.GetAggregatedData("8.8.8.8");

        return cache.Expiration;
    }

    private class RecordingCache : IDistributedCacheService
    {
        public TimeSpan? Expiration { get; private set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(default(T));

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        {
            Expiration = expiration;
            return Task.CompletedTask;
        }
    }

    private class FixedAggregationService(Dictionary<string, object?> data) : IAggregationService
    {
        public Task<AggregatedItemDto> GetAggregatedData(
            string ip,
            string? category = null,
            SortField? sortBy = null,
            bool descending = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AggregatedItemDto("Athens", "Greece", 37.98, 23.73, data));
    }
}
