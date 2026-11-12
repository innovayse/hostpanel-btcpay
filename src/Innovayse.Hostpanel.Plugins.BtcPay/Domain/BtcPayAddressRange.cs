using System.Net;

namespace Innovayse.Hostpanel.Plugins.BtcPay.Domain;

/// <summary>
/// A block of IP addresses written as a network address and the number of leading bits all its members share, such as
/// <c>10.0.0.0/8</c>.
/// </summary>
/// <param name="Network">The first address of the block.</param>
/// <param name="PrefixBits">
/// How many leading bits an address must share with the network address to be in the block.
/// </param>
internal sealed record BtcPayAddressRange(IPAddress Network, int PrefixBits)
{
    /// <summary>
    /// The number of bits in one byte of an address.
    /// </summary>
    private const int BitsPerByte = 8;

    /// <summary>
    /// A byte with every bit set, the start of the mask for the last partly shared byte.
    /// </summary>
    private const int FullByte = 0xFF;

    /// <summary>
    /// Tells whether an address belongs to the block. An address of the other family (IPv4 against IPv6) never does.
    /// </summary>
    /// <param name="address">The address to test.</param>
    /// <returns>
    /// <see langword="true"/> when the first <see cref="PrefixBits"/> bits equal those of the network.
    /// </returns>
    public bool Contains(IPAddress address)
    {
        var network = Network.GetAddressBytes();
        var candidate = address.GetAddressBytes();
        if (network.Length != candidate.Length)
        {
            return false;
        }

        var wholeBytes = PrefixBits / BitsPerByte;
        var restBits = PrefixBits % BitsPerByte;
        for (var index = 0; index < wholeBytes; index++)
        {
            if (network[index] != candidate[index])
            {
                return false;
            }
        }

        if (restBits == 0)
        {
            return true;
        }

        var mask = (FullByte << (BitsPerByte - restBits)) & FullByte;
        return (network[wholeBytes] & mask) == (candidate[wholeBytes] & mask);
    }
}
