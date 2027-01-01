using APIAggregator.API.Features.Statistics;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Statistics;

public class StatisticsServiceTests
{
    private readonly StatisticsService _service = new(NullLogger<StatisticsService>.Instance);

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
}
