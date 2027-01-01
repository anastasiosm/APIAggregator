using APIAggregator.API.Features.Statistics;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Statistics;

public class StatisticsServiceTests
{
    private readonly FakeClock _clock = new();
    private readonly StatisticsService _service;

    public StatisticsServiceTests()
    {
        _service = new StatisticsService(NullLogger<StatisticsService>.Instance, _clock);
    }

    [Fact]
    public async Task RequestsAreCountedInTheRightBucket()
    {
        foreach (var duration in new double[] { 100, 199, 200, 500, 501 })
            _service.RecordRequest("Weather", duration);

        var weather = (await _service.GetStatistics()).Statistics.Single();

        Assert.Equal(5, weather.TotalRequests);
        Assert.Equal(300.0, weather.AverageResponseTime);
        Assert.Equal(new PerformanceBucketsDto(Fast: 2, Average: 2, Slow: 1), weather.PerformanceBuckets);
    }

    [Fact]
    public async Task EachApiHasItsOwnTotals()
    {
        _service.RecordRequest("Weather", 100);
        _service.RecordRequest("IpStack", 100);
        _service.RecordRequest("IpStack", 100);

        var totals = (await _service.GetStatistics()).Statistics.ToDictionary(s => s.ApiName, s => s.TotalRequests);

        Assert.Equal(1, totals["Weather"]);
        Assert.Equal(2, totals["IpStack"]);
    }

    [Fact]
    public async Task ConcurrentRequests_AreAllCounted()
    {
        Parallel.For(0, 10_000, _ => _service.RecordRequest("Weather", 100));

        Assert.Equal(10_000, (await _service.GetStatistics()).Statistics.Single().TotalRequests);
    }

    [Fact]
    public void RecentPerformance_IgnoresRequestsOlderThanFiveMinutes()
    {
        _service.RecordRequest("Weather", 100);
        _service.RecordRequest("Weather", 100);
        _clock.Now = _clock.Now.AddMinutes(6);
        _service.RecordRequest("Weather", 400);

        Assert.Equal(new RecentPerformance("Weather", 1, 400, 200), _service.GetRecentPerformance().Single());
    }

    [Fact]
    public void RecentPerformance_CombinesTheLastMinutes()
    {
        _service.RecordRequest("Weather", 100);
        _clock.Now = _clock.Now.AddMinutes(4);
        _service.RecordRequest("Weather", 300);

        Assert.Equal(new RecentPerformance("Weather", 2, 200, 200), _service.GetRecentPerformance().Single());
    }

    [Fact]
    public void RecentPerformance_WithoutRecentRequests_IsZero()
    {
        _service.RecordRequest("Weather", 100);
        _clock.Now = _clock.Now.AddHours(1);

        Assert.Equal(new RecentPerformance("Weather", 0, 0, 100), _service.GetRecentPerformance().Single());
    }

    private class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
