using System.Net;
using System.Net.Sockets;

namespace APIAggregator.API.Infrastructure.Services;

/// <summary>
/// Accepts only complete IP addresses and returns them in one standard form.
/// </summary>
public static class IpAddressNormalizer
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = "";

        // A scope ("fe80::1%eth0") has no meaning outside the machine that wrote it
        if (input == null || input.Contains('%') || !IPAddress.TryParse(input, out var address))
            return false;

        // IPAddress also accepts short forms, such as "1" for 0.0.0.1
        if (address.AddressFamily == AddressFamily.InterNetwork && address.ToString() != input)
            return false;

        normalized = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        return true;
    }
}
