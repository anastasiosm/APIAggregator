using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Features.Aggregation;

public class AggregationControllerTests
{
    [Fact]
    public async Task InvalidIp_ReturnsProblemDetailsWith400()
    {
        // The services are never reached when the IP is invalid
        var controller = new AggregationController(null!, null!, NullLogger<AggregationController>.Instance);

        var response = await controller.GetAggregatedData(ip: "8.8.8.8?fields=ip");

        var result = (ObjectResult)response.Result!;
        Assert.Equal(400, result.StatusCode);
        Assert.Equal(400, ((ProblemDetails)result.Value!).Status);
    }
}
