using APIAggregator.API.Infrastructure.Caching;

namespace APIAggregator.API.Features.Aggregation;

/// <summary>
/// Decorator that adds caching capabilities to IAggregationService implementations.
/// </summary>
public class CachedAggregationService : IAggregationService
{
	private readonly IAggregationService _innerService;
	private readonly IDistributedCacheService _cacheService;
	private readonly ILogger<CachedAggregationService> _logger;
	private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

	// Short, so a failed provider recovers quickly, but not zero, so an outage does not use up our API quotas
	private static readonly TimeSpan IncompleteCacheDuration = TimeSpan.FromSeconds(30);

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
		var aggregated = await _innerService.GetAggregatedData(ip, category, sortBy, descending, cancellationToken);

		// 3. Cache the result
		var isComplete = aggregated.Data.Values.All(value => value != null);
		await _cacheService.SetAsync(
			cacheKey, aggregated, isComplete ? CacheDuration : IncompleteCacheDuration, cancellationToken);

		return aggregated;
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



