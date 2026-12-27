using System;
using System.Globalization;
using System.Text;

namespace EmvQr;

/// <summary>
/// CRC-16/CCITT-FALSE (polynomial 0x1021, initial value 0xFFFF), the checksum
/// carried in data object 63 of an EMVCo QR payload.
/// </summary>
public static class Crc16
{
    /// <summary>Computes the CRC over the UTF-8 bytes of <paramref name="text"/>.</summary>
    /// <param name="text">The payload up to and including <c>6304</c>.</param>
    /// <returns>The 16-bit checksum.</returns>
    public static ushort Compute(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Compute(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Computes the CRC over <paramref name="data"/>.</summary>
    /// <param name="data">The bytes to checksum.</param>
    /// <returns>The 16-bit checksum.</returns>
    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        int crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc ^= b << 8;
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF;
            }
        }

        return (ushort)crc;
    }

    /// <summary>Formats a checksum as four upper-case hexadecimal digits.</summary>
    /// <param name="crc">The checksum.</param>
    /// <returns>For example <c>"29B1"</c>.</returns>
    public static string ToHex(ushort crc) => crc.ToString("X4", CultureInfo.InvariantCulture);
}
