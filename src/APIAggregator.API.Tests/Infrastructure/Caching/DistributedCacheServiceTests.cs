using System.Text.Json;
using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace APIAggregator.API.Tests.Infrastructure.Caching;

public class DistributedCacheServiceTests
{
    private record ProviderData(double TemperatureC);

    [Fact]
    public async Task GetAsync_AfterSetAsync_ProducesSameApiJsonAsOriginal()
    {
        // Arrange
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var service = new DistributedCacheService(cache, NullLogger<DistributedCacheService>.Instance);
        var original = new AggregatedItemDto(
            "Athens", "Greece", 37.98, 23.73,
            new Dictionary<string, object?> { ["Weather"] = new ProviderData(18.5) });

        // Act
        await service.SetAsync("key", original);
        var cached = await service.GetAsync<AggregatedItemDto>("key");

        // Assert: JsonSerializerOptions.Web matches the defaults MVC uses for responses
        Assert.NotNull(cached);
        Assert.Equal(
            JsonSerializer.Serialize(original, JsonSerializerOptions.Web),
            JsonSerializer.Serialize(cached, JsonSerializerOptions.Web));
    }
}
