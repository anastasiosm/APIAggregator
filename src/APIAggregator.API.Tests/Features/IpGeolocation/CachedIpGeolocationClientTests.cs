using APIAggregator.API.Features.IpGeolocation;
using APIAggregator.API.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace APIAggregator.API.Tests.Features.IpGeolocation;

public class CachedIpGeolocationClientTests
{
    private static readonly IpLocationDto Athens = new("Athens", "Greece", 37.98, 23.73);

    private readonly CountingClient _inner = new();
    private readonly CachedIpGeolocationClient _client;

    public CachedIpGeolocationClientTests()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        _client = new CachedIpGeolocationClient(
            _inner, new DistributedCacheService(cache, NullLogger<DistributedCacheService>.Instance));
    }

    [Fact]
    public async Task SameIp_IsLookedUpOnce()
    {
        _inner.Location = Athens;

        await _client.GetLocationByIpAsync("8.8.8.8", CancellationToken.None);
        var second = await _client.GetLocationByIpAsync("8.8.8.8", CancellationToken.None);

        Assert.Equal(Athens, second);
        Assert.Equal(1, _inner.Calls);
    }

    [Fact]
    public async Task DifferentIps_AreLookedUpSeparately()
    {
        _inner.Location = Athens;

        await _client.GetLocationByIpAsync("8.8.8.8", CancellationToken.None);
        await _client.GetLocationByIpAsync("1.1.1.1", CancellationToken.None);

        Assert.Equal(2, _inner.Calls);
    }

    [Fact]
    public async Task FailedLookup_IsNotRemembered()
    {
        await _client.GetLocationByIpAsync("8.8.8.8", CancellationToken.None);
        _inner.Location = Athens;

        Assert.Equal(Athens, await _client.GetLocationByIpAsync("8.8.8.8", CancellationToken.None));
    }

    private class CountingClient : IIpGeolocationClient
    {
        public IpLocationDto? Location { get; set; }

        public int Calls { get; private set; }

        public Task<IpLocationDto?> GetLocationByIpAsync(string ip, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Location);
        }
    }
}
