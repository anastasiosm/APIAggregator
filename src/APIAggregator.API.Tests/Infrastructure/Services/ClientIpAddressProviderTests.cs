using System.Net;
using APIAggregator.API.Infrastructure.Http;
using APIAggregator.API.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace APIAggregator.API.Tests.Infrastructure.Services;

public class ClientIpAddressProviderTests
{
    private const string Proxy = "203.0.113.10";
    private const string Client = "1.1.1.1";

    [Fact]
    public async Task ForwardedHeader_FromUnknownSender_IsIgnored()
    {
        Assert.Equal("9.9.9.9", await GetIpAsync(connection: "9.9.9.9", forwardedFor: Client));
    }

    [Fact]
    public async Task ForwardedHeader_FromTrustedAddress_IsUsed()
    {
        Assert.Equal(Client, await GetIpAsync(Proxy, Client, ("TrustedProxies:Addresses:0", Proxy)));
    }

    [Fact]
    public async Task ForwardedHeader_FromTrustedNetwork_IsUsed()
    {
        Assert.Equal(Client, await GetIpAsync(Proxy, Client, ("TrustedProxies:Networks:0", "203.0.113.0/24")));
    }

    [Fact]
    public async Task ForwardedHeader_WithFakeFirstEntry_UsesTheOneAddedByTheProxy()
    {
        Assert.Equal(Client, await GetIpAsync(Proxy, $"6.6.6.6, {Client}", ("TrustedProxies:Addresses:0", Proxy)));
    }

    [Theory]
    [InlineData("127.0.0.1", "8.8.8.8")]
    [InlineData("::1", "8.8.8.8")]
    [InlineData("10.1.2.3", "8.8.8.8")]
    [InlineData("::ffff:172.18.0.1", "8.8.8.8")]
    [InlineData("172.217.0.1", "172.217.0.1")]
    public async Task FallbackIp_IsUsedOnlyForLocalAndPrivateAddresses(string connection, string expected)
    {
        Assert.Equal(expected, await GetIpAsync(connection, forwardedFor: null));
    }

    private static async Task<string> GetIpAsync(
        string connection, string? forwardedFor, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build();
        var services = new ServiceCollection().AddTrustedProxies(configuration).BuildServiceProvider();

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(connection);
        if (forwardedFor != null)
            context.Request.Headers["X-Forwarded-For"] = forwardedFor;

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());
        await middleware.Invoke(context);

        return new ClientIpAddressProvider(
            new HttpContextAccessor { HttpContext = context },
            NullLogger<ClientIpAddressProvider>.Instance).GetClientIpAddress();
    }
}
