using APIAggregator.API.Features.Statistics;
using Microsoft.Extensions.Logging;

namespace APIAggregator.API.Tests.Features.Statistics;

public class PerformanceMonitorTests
{
    private readonly FakeStatistics _statistics = new();
    private readonly RecordingLogger _logger = new();

    [Theory]
    [InlineData(5, 301, 1)]
    [InlineData(5, 300, 0)]
    [InlineData(4, 900, 0)]
    public void Warning_NeedsMoreThanFiftyPercentAndFiveRequests(int requests, double recentAverage, int expectedWarnings)
    {
        CheckWith(requests, recentAverage);

        Assert.Equal(expectedWarnings, _logger.Levels.Count(level => level == LogLevel.Warning));
    }

    [Fact]
    public void SlowPeriod_IsLoggedOnceWhenItStartsAndOnceWhenItEnds()
    {
        var monitor = CheckWith(10, 400);
        monitor.Check();
        monitor.Check();

        _statistics.Result = [new("Weather", 10, 200, 200)];
        monitor.Check();
        monitor.Check();

        Assert.Equal("Warning,Information", string.Join(",", _logger.Levels));
    }

    [Fact]
    public async Task FailedCheck_DoesNotStopTheMonitor()
    {
        _statistics.FailFirstCall = true;
        using var monitor = new PerformanceMonitor(_statistics, _logger) { Interval = TimeSpan.FromMilliseconds(5) };

        await monitor.StartAsync(CancellationToken.None);
        await _statistics.SecondCall.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await monitor.StopAsync(CancellationToken.None);

        Assert.Equal(LogLevel.Error, _logger.Levels.First());
        Assert.False(monitor.ExecuteTask!.IsFaulted);
    }

    private PerformanceMonitor CheckWith(int requests, double recentAverage)
    {
        _statistics.Result = [new("Weather", requests, recentAverage, 200)];
        var monitor = new PerformanceMonitor(_statistics, _logger);
        monitor.Check();
        return monitor;
    }

    private class FakeStatistics : IStatisticsService
    {
        private int _calls;

        public IReadOnlyList<RecentPerformance> Result { get; set; } = [];

        public bool FailFirstCall { get; set; }

        public TaskCompletionSource SecondCall { get; } = new();

        public IReadOnlyList<RecentPerformance> GetRecentPerformance()
        {
            _calls++;
            if (FailFirstCall && _calls == 1)
                throw new InvalidOperationException("test");
            if (_calls == 2)
                SecondCall.TrySetResult();
            return Result;
        }

        public void RecordRequest(string apiName, double totalMilliseconds) => throw new NotSupportedException();

        public Task<StatisticsDto> GetStatistics(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private class RecordingLogger : ILogger<PerformanceMonitor>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }
}
