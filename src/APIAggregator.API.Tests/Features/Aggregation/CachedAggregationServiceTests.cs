using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace APIAggregator.API.Tests.Features.Aggregation;

public class CachedAggregationServiceTests
{
    private const string Ip = "8.8.8.8";

    private readonly CountingAggregationService _inner = new();
    private readonly CachedAggregationService _service;

    public CachedAggregationServiceTests()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        _service = new CachedAggregationService(
            _inner,
            new DistributedCacheService(cache, NullLogger<DistributedCacheService>.Instance),
            NullLogger<CachedAggregationService>.Instance);
    }

    [Fact]
    public async Task SameQuery_IsServedFromCache()
    {
        await _service.GetAggregatedData(Ip, "Sports", SortField.Relevance, true);
        await _service.GetAggregatedData(Ip, "Sports", SortField.Relevance, true);

        Assert.Equal(1, _inner.Calls);
    }

    [Fact]
    public async Task DifferentCategory_IsNotServedFromSameEntry()
    {
        await _service.GetAggregatedData(Ip, "Sports");
        await _service.GetAggregatedData(Ip, "Tech");
        await _service.GetAggregatedData(Ip);

        Assert.Equal(3, _inner.Calls);
    }

    [Fact]
    public async Task DifferentSorting_IsNotServedFromSameEntry()
    {
        await _service.GetAggregatedData(Ip);
        await _service.GetAggregatedData(Ip, null, SortField.Relevance);
        await _service.GetAggregatedData(Ip, null, SortField.Relevance, true);

        Assert.Equal(3, _inner.Calls);
    }

    private class CountingAggregationService : IAggregationService
    {
        public int Calls { get; private set; }

        public Task<AggregatedItemDto> GetAggregatedData(
            string ip,
            string? category = null,
            SortField? sortBy = null,
            bool descending = false,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new AggregatedItemDto("Athens", "Greece", 37.98, 23.73, new()));
        }
    }
}
