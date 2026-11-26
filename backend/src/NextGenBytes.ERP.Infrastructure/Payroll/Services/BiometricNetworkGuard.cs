using System.Net;
using System.Net.Sockets;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public static class BiometricNetworkGuard
{
    private static readonly HashSet<int> BlockedInternalServicePorts =
    [
        1433, 1434, 3306, 5432, 6379, 27017, 9200, 9300, 5000, 5001, 5173
    ];

    public static bool TryValidateEndpoint(
        string? ipAddress,
        int port,
        bool allowLoopback,
        out IPAddress? parsedIp,
        out string error)
    {
        parsedIp = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            error = "Device IP address is required.";
            return false;
        }

        if (!IPAddress.TryParse(ipAddress.Trim(), out var ip))
        {
            error = "Device IP address must be a valid literal IPv4 or IPv6 address (DNS hostnames are not permitted).";
            return false;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip) || IPAddress.Broadcast.Equals(ip))
        {
            error = "Unspecified or broadcast IP addresses are not allowed for biometric devices.";
            return false;
        }

        if (IPAddress.IsLoopback(ip) && !allowLoopback)
        {
            error = "Loopback addresses are not permitted for biometric devices outside Development/Testing.";
            return false;
        }

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();
            // Reject 0.0.0.0/8, link-local / cloud metadata 169.254.0.0/16, multicast/reserved >= 224.0.0.0
            if (bytes[0] == 0 ||
                (bytes[0] == 169 && bytes[1] == 254) ||
                bytes[0] >= 224)
            {
                error = "Link-local, metadata, multicast, or reserved IPv4 addresses are not permitted.";
                return false;
            }
        }
        else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || ip.IsIPv6SiteLocal)
            {
                error = "Link-local or multicast IPv6 addresses are not permitted for biometric devices.";
                return false;
            }
        }

        if (port < 1024 || port > 65535 || BlockedInternalServicePorts.Contains(port))
        {
            error = "Biometric device port must be between 1024 and 65535 and cannot target reserved internal service ports.";
            return false;
        }

        parsedIp = ip;
        return true;
    }
}
