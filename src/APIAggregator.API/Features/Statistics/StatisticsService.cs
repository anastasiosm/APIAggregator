using System.Collections.Concurrent;

namespace APIAggregator.API.Features.Statistics;

/// <summary>
/// Statistics tracking
/// </summary>
public class StatisticsService : IStatisticsService
{
	private readonly ILogger<StatisticsService> _logger;
	// we need a thread-safe collection as this service may be accessed concurrently.
	private readonly ConcurrentBag<RequestMetric> _metrics = new();

	public StatisticsService(ILogger<StatisticsService> logger)
	{
		_logger = logger ?? throw new ArgumentNullException(nameof(logger));
	}

	
	public async Task<StatisticsDto> GetStatistics(CancellationToken cancellationToken = default)
	{
		var groupedMetrics = _metrics
			.GroupBy(m => m.ApiName)
			.Select(g =>
			{
				var totalRequests = g.Count();
				var averageResponseTime = g.Average(m => m.DurationMs);
				var fastCount = g.Count(m => m.DurationMs < 200);
				var averageCount = g.Count(m => m.DurationMs >= 200 && m.DurationMs <= 500);
				var slowCount = g.Count(m => m.DurationMs > 500);

				return new ApiStatisticsDto(
					ApiName: g.Key,
					TotalRequests: totalRequests,
					AverageResponseTime: averageResponseTime,
					PerformanceBuckets: new PerformanceBucketsDto(
						Fast: fastCount,
						Average: averageCount,
						Slow: slowCount
					)
				);
			})
			.ToList();

		var stats = new StatisticsDto(Statistics: groupedMetrics);

		return await Task.FromResult(stats);
	}

	/// <summary>
	/// is called from Handler to record request duration.
	/// </summary>
	/// <param name="apiName"></param>
	/// <param name="totalMilliseconds"></param>
	public void RecordRequest(string apiName, double totalMilliseconds)
	{
		_logger.LogInformation(
			"[{ApiName}] Recorded request with duration {Duration} ms",
			apiName,
			totalMilliseconds);

		_metrics.Add(new RequestMetric
		{
			ApiName = apiName,
			DurationMs = totalMilliseconds,
			Timestamp = DateTime.UtcNow
		});		
	}
}

/// <summary>
/// Represents a single API request metric 
/// </summary>
public class RequestMetric
{
	public string ApiName { get; set; }
	public double DurationMs { get; set; }
	public DateTime Timestamp { get; set; }
}
