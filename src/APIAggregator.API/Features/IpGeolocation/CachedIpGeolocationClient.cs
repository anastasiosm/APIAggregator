using APIAggregator.API.Infrastructure.Caching;

namespace APIAggregator.API.Features.IpGeolocation;

/// <summary>
/// Decorator that remembers the location of an IP address for a day.
/// It rarely changes, while the free IPStack plan allows few requests.
/// </summary>
public class CachedIpGeolocationClient : IIpGeolocationClient
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private readonly IIpGeolocationClient _innerClient;
    private readonly IDistributedCacheService _cacheService;

    public CachedIpGeolocationClient(IIpGeolocationClient innerClient, IDistributedCacheService cacheService)
    {
        _innerClient = innerClient;
        _cacheService = cacheService;
    }

    public async Task<IpLocationDto?> GetLocationByIpAsync(string ip, CancellationToken cancellationToken)
    {
        var cacheKey = $"Location:{ip}";

        var cached = await _cacheService.GetAsync<IpLocationDto>(cacheKey, cancellationToken);
        if (cached != null)
            return cached;

        var location = await _innerClient.GetLocationByIpAsync(ip, cancellationToken);

        // A failure is not remembered, so the next request tries again
        if (location != null)
            await _cacheService.SetAsync(cacheKey, location, CacheDuration, cancellationToken);

        return location;
    }
}
