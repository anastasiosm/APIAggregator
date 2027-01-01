using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace APIAggregator.API.Infrastructure.Http;

/// <summary>
/// Accepts X-Forwarded-For and X-Forwarded-Proto only from proxies we trust.
/// Any client can send these headers, so from anyone else they are ignored.
/// </summary>
public static class TrustedProxyConfiguration
{
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // Added to the ASP.NET Core default, which trusts only loopback
            foreach (var proxy in configuration.GetSection("TrustedProxies:Addresses").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.Parse(proxy));

            foreach (var network in configuration.GetSection("TrustedProxies:Networks").Get<string[]>() ?? [])
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });
    }
}
