using System.Net;
using System.Net.Sockets;

namespace Bit.BlazorUI;

/// <summary>
/// Which addresses a browser may have the provider fetch: only what the browser could fetch itself, since the provider, or
/// a model server in the app's own network, may reach further than the browser does.
/// </summary>
internal static class BitAiPublicAddresses
{
    // Names that only ever resolve inside a network (RFC 6761, 6762 and 8375, and the one ICANN reserved for private use).
    private static readonly string[] InternalSuffixes = [".localhost", ".local", ".internal", ".home.arpa"];

    /// <summary>Whether an address is an http or https one whose host is not one of an internal network by its name or its IP.</summary>
    internal static bool IsPublic(Uri uri)
    {
        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)) return false;

        // Uri has already read the other spellings of an IPv4 address (http://2130706433, http://0x7f.1) as the address.
        var host = uri.IdnHost.TrimEnd('.');
        if (IPAddress.TryParse(host, out var address)) return IsPublic(address);

        // A name with no dot is a machine of the network, or localhost.
        return host.Contains('.') && !InternalSuffixes.Any(s => host.EndsWith(s, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPublic(IPAddress address)
    {
        if (address.AddressFamily is AddressFamily.InterNetwork) return IsPublicV4(address.GetAddressBytes());

        var bytes = address.GetAddressBytes();

        // An IPv4 address written as an IPv6 one: mapped, NAT64 (64:ff9b::/96) and 6to4 (2002::/16).
        if (address.IsIPv4MappedToIPv6 || bytes.AsSpan(0, 12).SequenceEqual((ReadOnlySpan<byte>)[0, 0x64, 0xff, 0x9b, 0, 0, 0, 0, 0, 0, 0, 0])) return IsPublicV4(bytes.AsSpan(12));
        if (bytes[0] is 0x20 && bytes[1] is 0x02) return IsPublicV4(bytes.AsSpan(2, 4));

        // The rest of what is public is in 2000::/3: loopback, unique local, link-local and multicast addresses are not.
        return (bytes[0] & 0xe0) is 0x20;
    }

    private static bool IsPublicV4(ReadOnlySpan<byte> ip) => (ip[0], ip[1]) switch
    {
        (0 or 10 or 127 or >= 224, _) => false, // This network, private, loopback, multicast and reserved.
        (100, >= 64 and <= 127) => false,       // Shared address space of a carrier, and of some clouds' metadata.
        (169, 254) => false,                    // Link-local: the metadata service of most clouds.
        (172, >= 16 and <= 31) => false,        // Private.
        (192, 168) => false,                    // Private.
        (198, 18 or 19) => false,               // Benchmarking.
        (192, 0) when ip[2] is 0 => false,      // Protocol assignments.
        _ => true,
    };
}
