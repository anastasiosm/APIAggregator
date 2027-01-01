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

	private readonly TimeProvider _timeProvider;

	public StatisticsService(ILogger<StatisticsService> logger, TimeProvider timeProvider)
	{
		_timeProvider = timeProvider;
		_logger = logger ?? throw new ArgumentNullException(nameof(logger));
	}

	
	public Task<StatisticsDto> GetStatistics(CancellationToken cancellationToken = default)
	{
		var statistics = _counters
			.Select(entry => entry.Value.ToDto(entry.Key))
			.ToList();

		return Task.FromResult(new StatisticsDto(statistics));
	}

	public IReadOnlyList<RecentPerformance> GetRecentPerformance()
	{
		var minute = CurrentMinute;

		return _counters
			.Select(entry => entry.Value.ToRecentPerformance(entry.Key, minute))
			.ToList();
	}

	private long CurrentMinute => _timeProvider.GetUtcNow().ToUnixTimeSeconds() / 60;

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

		_counters.GetOrAdd(apiName, _ => new ApiCounters()).Record(totalMilliseconds, CurrentMinute);
	}

	private class ApiCounters
	{
		private const int RecentMinutes = 5;

		// One total for each of the last minutes. An old one is overwritten when its position is needed again
		private readonly (long Minute, int Requests, double Milliseconds)[] _recent =
			new (long, int, double)[RecentMinutes];

		private readonly Lock _lock = new();
		private int _fast;
		private int _average;
		private int _slow;
		private double _totalMilliseconds;

		public void Record(double milliseconds, long minute)
		{
			lock (_lock)
			{
				_totalMilliseconds += milliseconds;

				ref var current = ref _recent[minute % RecentMinutes];
				if (current.Minute != minute)
					current = (minute, 0, 0);
				current.Requests++;
				current.Milliseconds += milliseconds;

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

		public RecentPerformance ToRecentPerformance(string apiName, long minute)
		{
			lock (_lock)
			{
				var recent = _recent.Where(m => m.Minute > minute - RecentMinutes).ToList();
				var requests = recent.Sum(m => m.Requests);
				var totalRequests = _fast + _average + _slow;

				return new RecentPerformance(
					apiName,
					requests,
					RecentAverage: requests == 0 ? 0 : recent.Sum(m => m.Milliseconds) / requests,
					OverallAverage: totalRequests == 0 ? 0 : _totalMilliseconds / totalRequests);
			}
		}
	}
}
