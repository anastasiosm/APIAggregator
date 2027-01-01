using System.Net;

namespace APIAggregator.API.Infrastructure.Services;

public class ClientIpAddressProvider : IClientIpAddressProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ClientIpAddressProvider> _logger;
    
    // Fallback IP for development/testing (Google's public DNS)
    private const string FallbackIp = "8.8.8.8";

    private static readonly IPNetwork[] PrivateNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16")
    ];

    public ClientIpAddressProvider(
        IHttpContextAccessor httpContextAccessor,
        ILogger<ClientIpAddressProvider> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public string GetClientIpAddress()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
        {
            _logger.LogWarning("HttpContext is null, returning fallback IP");
            return FallbackIp;
        }

        // The forwarded headers middleware has already replaced this with the
        // client address, when the request came through a trusted proxy
        var address = httpContext.Connection.RemoteIpAddress;

        if (address == null || IsLocalOrPrivate(address))
        {
            _logger.LogDebug("Detected local or private IP: {Ip}, using fallback: {FallbackIp}", address, FallbackIp);
            return FallbackIp;
        }

        return address.ToString();
    }

    private static bool IsLocalOrPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return IPAddress.IsLoopback(address)
            || address.IsIPv6UniqueLocal
            || address.IsIPv6LinkLocal
            || PrivateNetworks.Any(network => network.Contains(address));
    }
}
