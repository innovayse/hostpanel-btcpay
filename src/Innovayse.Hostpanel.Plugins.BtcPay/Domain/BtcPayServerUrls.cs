using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// Checks the address of the merchant's BTCPay Server. The server is the merchant's own, so the address is typed by an
/// operator; it is accepted only when it names a public host over <c>https</c>. Otherwise the host application could be
/// pointed at a service inside its own network and made to call it with the merchant's API key. Only the address itself
/// and its name are judged: the plugin does not resolve the name, so a public name that an attacker points at a private
/// address is not caught here.
/// </summary>
internal static class BtcPayServerUrls
{
    /// <summary>
    /// The character that separates the labels of a host name.
    /// </summary>
    private const char LabelSeparator = '.';

    /// <summary>
    /// Name endings that only mean something inside a network or nowhere at all: loopback, multicast DNS, internal and
    /// home networks, and the names the standards keep for documentation and tests (<c>.test</c>, <c>.example</c>,
    /// <c>.invalid</c>).
    /// </summary>
    private static readonly string[] ReservedNameEndings =
    [
        ".localhost",
        ".local",
        ".localdomain",
        ".internal",
        ".lan",
        ".intranet",
        ".corp",
        ".home",
        ".home.arpa",
        ".test",
        ".example",
        ".invalid",
    ];

    /// <summary>
    /// The address blocks a public server never uses. IPv4: this network, private networks, shared address space,
    /// loopback, link-local (cloud metadata lives there), the protocol assignment block, the three documentation
    /// blocks, the deprecated 6to4 relay anycast block, the benchmarking block, and multicast with everything reserved
    /// above it. IPv6: the unspecified and loopback addresses with the deprecated IPv4 compatible block, the NAT64
    /// block and its local-use block (both carry an IPv4 address), Teredo (it carries an IPv4 address), the
    /// documentation block, 6to4 (it carries an IPv4 address), unique local, link-local, site-local and multicast.
    /// </summary>
    private static readonly BtcPayAddressRange[] ReservedRanges =
    [
        new(IPAddress.Parse("0.0.0.0"), 8),
        new(IPAddress.Parse("10.0.0.0"), 8),
        new(IPAddress.Parse("100.64.0.0"), 10),
        new(IPAddress.Parse("127.0.0.0"), 8),
        new(IPAddress.Parse("169.254.0.0"), 16),
        new(IPAddress.Parse("172.16.0.0"), 12),
        new(IPAddress.Parse("192.0.0.0"), 24),
        new(IPAddress.Parse("192.0.2.0"), 24),
        new(IPAddress.Parse("192.88.99.0"), 24),
        new(IPAddress.Parse("192.168.0.0"), 16),
        new(IPAddress.Parse("198.18.0.0"), 15),
        new(IPAddress.Parse("198.51.100.0"), 24),
        new(IPAddress.Parse("203.0.113.0"), 24),
        new(IPAddress.Parse("224.0.0.0"), 3),
        new(IPAddress.Parse("::"), 96),
        new(IPAddress.Parse("64:ff9b::"), 96),
        new(IPAddress.Parse("64:ff9b:1::"), 48),
        new(IPAddress.Parse("2001::"), 32),
        new(IPAddress.Parse("2001:db8::"), 32),
        new(IPAddress.Parse("2002::"), 16),
        new(IPAddress.Parse("fc00::"), 7),
        new(IPAddress.Parse("fe80::"), 10),
        new(IPAddress.Parse("fec0::"), 10),
        new(IPAddress.Parse("ff00::"), 8),
    ];

    /// <summary>
    /// Checks an address and puts it in the one form the plugin builds request addresses from.
    /// </summary>
    /// <param name="text">The address as the operator typed it; may be <see langword="null"/>.</param>
    /// <param name="address">
    /// The address without a trailing slash, for example <c>https://pay.example.com</c> or
    /// <c>https://example.com/btcpay</c>; <see langword="null"/> when the address is refused.
    /// </param>
    /// <returns>
    /// <see langword="true"/> for an absolute <c>https</c> address of a public host with no user info, query or
    /// fragment.
    /// </returns>
    public static bool TryNormalize(string? text, [NotNullWhen(true)] out string? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        var acceptable = uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0
            && IsPublicHost(uri);
        if (!acceptable)
        {
            return false;
        }

        address = uri.GetLeftPart(UriPartial.Path).TrimEnd(BtcPayCharacters.PathSeparator);
        return true;
    }

    /// <summary>
    /// Tells whether the host of an address is a public one.
    /// </summary>
    /// <param name="uri">The address.</param>
    /// <returns><see langword="true"/> for a public IP address or a name that is not reserved.</returns>
    private static bool IsPublicHost(Uri uri)
    {
        return uri.HostNameType switch
        {
            UriHostNameType.IPv4 or UriHostNameType.IPv6 =>
                IPAddress.TryParse(uri.DnsSafeHost, out var ip) && IsPublicAddress(ip),
            UriHostNameType.Dns => IsPublicName(uri.DnsSafeHost),
            _ => false,
        };
    }

    /// <summary>
    /// Tells whether an IP address lies outside every reserved block. An IPv4 address written inside IPv6 is judged as
    /// the IPv4 address it carries.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns><see langword="true"/> when no reserved block holds the address.</returns>
    private static bool IsPublicAddress(IPAddress address)
    {
        var candidate = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return !ReservedRanges.Any(range => range.Contains(candidate));
    }

    /// <summary>
    /// Tells whether a host name could be reached from the public internet: it has more than one label and does not end
    /// in a reserved suffix.
    /// </summary>
    /// <param name="host">The host name, in lower case.</param>
    /// <returns><see langword="true"/> for a dotted name that is not reserved.</returns>
    private static bool IsPublicName(string host)
    {
        var name = host.TrimEnd(LabelSeparator);
        return name.Contains(LabelSeparator)
            && !ReservedNameEndings.Any(ending => name.EndsWith(ending, StringComparison.Ordinal));
    }
}
