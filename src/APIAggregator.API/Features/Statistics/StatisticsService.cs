using System.Collections.Concurrent;

namespace APIAggregator.API.Features.Statistics;

/// <summary>
/// Statistics tracking
/// </summary>
public class StatisticsService : IStatisticsService
{
	private readonly ILogger<StatisticsService> _logger;

	// Totals per API instead of one entry per request, so memory does not grow with traffic
	private readonly ConcurrentDictionary<string, ApiCounters> _counters = new();

	public StatisticsService(ILogger<StatisticsService> logger)
	{
		_logger = logger ?? throw new ArgumentNullException(nameof(logger));
	}

	
	public Task<StatisticsDto> GetStatistics(CancellationToken cancellationToken = default)
	{
		var statistics = _counters
			.Select(entry => entry.Value.ToDto(entry.Key))
			.ToList();

		return Task.FromResult(new StatisticsDto(statistics));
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

		_counters.GetOrAdd(apiName, _ => new ApiCounters()).Record(totalMilliseconds);
	}

	private class ApiCounters
	{
		private readonly Lock _lock = new();
		private int _fast;
		private int _average;
		private int _slow;
		private double _totalMilliseconds;

		public void Record(double milliseconds)
		{
			lock (_lock)
			{
				_totalMilliseconds += milliseconds;

				if (milliseconds < 200)
					_fast++;
				else if (milliseconds <= 500)
					_average++;
				else
					_slow++;
			}
		}

		public ApiStatisticsDto ToDto(string apiName)
		{
			lock (_lock)
			{
				var totalRequests = _fast + _average + _slow;

				return new ApiStatisticsDto(
					ApiName: apiName,
					TotalRequests: totalRequests,
					AverageResponseTime: totalRequests == 0 ? 0 : _totalMilliseconds / totalRequests,
					PerformanceBuckets: new PerformanceBucketsDto(Fast: _fast, Average: _average, Slow: _slow));
			}
		}
	}
}
