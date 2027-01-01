using APIAggregator.API.Features.IpGeolocation;
using APIAggregator.API.Infrastructure.Caching;

namespace APIAggregator.API.Features.Aggregation;

/// <summary>
/// Decorator that caches responses and falls back to the last complete one when an external API is unavailable.
/// </summary>
public class CachedAggregationService : IAggregationService
{
	private readonly IAggregationService _innerService;
	private readonly IDistributedCacheService _cacheService;
	private readonly ILogger<CachedAggregationService> _logger;
	private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

	// Short, so a failed provider recovers quickly, but not zero, so an outage does not use up our API quotas
	private static readonly TimeSpan IncompleteCacheDuration = TimeSpan.FromSeconds(30);

	// Older weather would mislead more than it helps
	private static readonly TimeSpan FallbackDuration = TimeSpan.FromHours(1);

	public CachedAggregationService(
		IAggregationService innerService,
		IDistributedCacheService cacheService,
		ILogger<CachedAggregationService> logger)
	{
		_innerService = innerService;
		_cacheService = cacheService;
		_logger = logger;
	}

	public async Task<AggregatedItemDto> GetAggregatedData(
		string ip,
		string? category = null,
		SortField? sortBy = null,
		bool descending = false,
		CancellationToken cancellationToken = default)
	{
		var cacheKey = BuildCacheKey(ip, category, sortBy, descending);

		// 1. Try cache first
		var cachedResult = await _cacheService.GetAsync<AggregatedItemDto>(cacheKey, cancellationToken);
		if (cachedResult != null)
		{
			_logger.LogInformation("Returning cached result for {Ip}", ip);
			return cachedResult;
		}

		// 2. Delegate to inner service
		var fallbackKey = $"{cacheKey}:fallback";
		AggregatedItemDto aggregated;
		try
		{
			aggregated = await _innerService.GetAggregatedData(ip, category, sortBy, descending, cancellationToken);
		}
		catch (LocationUnavailableException)
		{
			var fallback = await _cacheService.GetAsync<AggregatedItemDto>(fallbackKey, cancellationToken);
			if (fallback == null)
				throw;

			_logger.LogWarning("Location unavailable, returning the last complete result");
			aggregated = fallback with { StaleData = fallback.Data.Keys.ToList() };
			await _cacheService.SetAsync(cacheKey, aggregated, IncompleteCacheDuration, cancellationToken);
			return aggregated;
		}

		// 3. Cache the result
		if (aggregated.Data.Values.All(value => value != null))
		{
			await _cacheService.SetAsync(cacheKey, aggregated, CacheDuration, cancellationToken);
			await _cacheService.SetAsync(fallbackKey, aggregated, FallbackDuration, cancellationToken);
			return aggregated;
		}

		aggregated = FillMissingData(
			aggregated, await _cacheService.GetAsync<AggregatedItemDto>(fallbackKey, cancellationToken));
		await _cacheService.SetAsync(cacheKey, aggregated, IncompleteCacheDuration, cancellationToken);
		return aggregated;
	}

	private static AggregatedItemDto FillMissingData(AggregatedItemDto aggregated, AggregatedItemDto? fallback)
	{
		var data = new Dictionary<string, object?>(aggregated.Data);
		var stale = new List<string>();

		foreach (var (name, value) in aggregated.Data)
		{
			if (value == null && fallback?.Data.GetValueOrDefault(name) is { } lastValue)
			{
				data[name] = lastValue;
				stale.Add(name);
			}
		}

		return stale.Count == 0 ? aggregated : aggregated with { Data = data, StaleData = stale };
	}

	/// <summary>
	/// Builds a key from everything that changes the response, so different queries never share an entry.
	/// </summary>
	private static string BuildCacheKey(string ip, string? category, SortField? sortBy, bool descending)
	{
		var key = $"Aggregated:{ip}";

		if (category != null)
			key += $":category={Uri.EscapeDataString(category)}";

		if (sortBy != null)
			key += $":sort={sortBy}:{(descending ? "desc" : "asc")}";

		return key;
	}
}



