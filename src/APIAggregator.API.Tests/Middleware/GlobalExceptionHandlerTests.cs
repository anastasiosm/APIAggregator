using System.Text.Json;
using APIAggregator.API.Features.IpGeolocation;
using APIAggregator.API.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIAggregator.API.Tests.Middleware;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task UnexpectedException_Returns500WithoutItsMessage()
    {
        var (status, body) = await HandleAsync(new Exception("secret-server:6379"));

        Assert.Equal(500, status);
        Assert.Equal(500, JsonDocument.Parse(body).RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("secret-server", body);
    }

    [Fact]
    public async Task UnavailableLocation_Returns502()
    {
        var (status, _) = await HandleAsync(new LocationUnavailableException());

        Assert.Equal(502, status);
    }

    private static async Task<(int Status, string Body)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        Assert.True(await handler.TryHandleAsync(context, exception, CancellationToken.None));

        context.Response.Body.Position = 0;
        return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync());
    }
}
