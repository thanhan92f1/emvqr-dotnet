using EmvQr;
using Xunit;

namespace EmvQr.Tests;

public class Crc16Tests
{
    [Fact]
    public void MatchesTheStandardCheckValue()
    {
        // CRC-16/CCITT-FALSE check value for "123456789".
        Assert.Equal(0x29B1, Crc16.Compute("123456789"));
    }

    [Fact]
    public void EmptyInputGivesInitialValue()
    {
        Assert.Equal(0xFFFF, Crc16.Compute(string.Empty));
    }

    [Theory]
    [InlineData(0x0000, "0000")]
    [InlineData(0x29B1, "29B1")]
    [InlineData(0x00AF, "00AF")]
    public void FormatsAsFourUpperCaseHexDigits(int crc, string expected)
    {
        Assert.Equal(expected, Crc16.ToHex((ushort)crc));
    }
}
