namespace APIAggregator.API.Features.Statistics;

/// <summary>
/// Checks every minute whether an external API has become much slower than usual, and logs when that starts and ends.
/// </summary>
public class PerformanceMonitor : BackgroundService
{
    // Slower than usual by more than 50%
    private const double SlowFactor = 1.5;

    // With fewer requests, one slow response would look like a problem
    private const int MinimumRequests = 5;

    private readonly IStatisticsService _statistics;
    private readonly ILogger<PerformanceMonitor> _logger;
    private readonly HashSet<string> _slowApis = [];

    public PerformanceMonitor(IStatisticsService statistics, ILogger<PerformanceMonitor> logger)
    {
        _statistics = statistics;
        _logger = logger;
    }

    internal TimeSpan Interval { get; init; } = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Check();
            }
            catch (Exception ex)
            {
                // An exception that leaves a background service stops the whole application
                _logger.LogError(ex, "Performance check failed");
            }
        }
    }

    internal void Check()
    {
        foreach (var api in _statistics.GetRecentPerformance())
        {
            if (api.RecentRequests < MinimumRequests)
                continue;

            var isSlow = api.RecentAverage > api.OverallAverage * SlowFactor;

            // Add and Remove return true only when the state changes, so each change is logged once
            if (isSlow && _slowApis.Add(api.ApiName))
            {
                _logger.LogWarning(
                    "{ApiName} is slower than usual: {RecentAverage:F0} ms in the last 5 minutes, {OverallAverage:F0} ms overall",
                    api.ApiName, api.RecentAverage, api.OverallAverage);
            }
            else if (!isSlow && _slowApis.Remove(api.ApiName))
            {
                _logger.LogInformation(
                    "{ApiName} is back to normal: {RecentAverage:F0} ms in the last 5 minutes, {OverallAverage:F0} ms overall",
                    api.ApiName, api.RecentAverage, api.OverallAverage);
            }
        }
    }
}
