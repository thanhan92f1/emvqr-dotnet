using EmvQr;
using Xunit;

namespace EmvQr.Tests;

public class EmvQrCodeTests
{
    [Fact]
    public void ParsesAMerchantCode()
    {
        EmvQrCode code = EmvQrCode.Parse(TestVectors.Merchant);

        Assert.Equal(PointOfInitiation.StaticCode, code.PointOfInitiation);
        Assert.Equal("5812", code.MerchantCategoryCode);
        Assert.Equal("840", code.CurrencyCode);
        Assert.Equal(12.5m, code.Amount);
        Assert.Equal("US", code.CountryCode);
        Assert.Equal("Example Cafe", code.MerchantName);
        Assert.Equal("Springfield", code.MerchantCity);
        Assert.Null(code.PostalCode);
        Assert.Equal("INV-1001", code.BillNumber);
        Assert.Equal("T1", code.TerminalLabel);
        Assert.Null(code.Purpose);
        Assert.Equal("A047", code.Crc);

        DataObject account = Assert.Single(code.MerchantAccounts);
        Assert.Equal("26", account.Id);
        Assert.True(account.IsTemplate);
        Assert.Equal("com.example.pay", account.Find("00")?.Value);
        Assert.Equal("MERCHANT-42", account.Find("01")?.Value);
        Assert.Equal(TestVectors.Merchant, code.Payload);
    }

    [Fact]
    public void LowerCaseCrcIsAccepted()
    {
        string payload = TestVectors.Merchant[..^4] + "a047";
        Assert.True(EmvQrCode.TryParse(payload, out _, out _));
    }

    [Fact]
    public void WrongCrcIsRejectedWithTheExpectedValue()
    {
        string payload = TestVectors.Merchant[..^4] + "0000";
        EmvQrFormatException ex = Assert.Throws<EmvQrFormatException>(() => EmvQrCode.Parse(payload));
        Assert.Contains("A047", ex.Message, System.StringComparison.Ordinal);
    }

    [Fact]
    public void TamperedContentIsRejected()
    {
        string tampered = TestVectors.VietQrWithAmount.Replace("5405500005802", "5405900005802", System.StringComparison.Ordinal);
        Assert.False(EmvQrCode.TryParse(tampered, out EmvQrCode? code, out string? error));
        Assert.Null(code);
        Assert.Contains("CRC mismatch", error, System.StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("000201")]
    [InlineData("0002016304ABCD")]
    [InlineData("no crc at the end of this text")]
    [InlineData("0002016304ZZZZ")]
    public void RejectsMalformedPayloads(string payload)
    {
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void NullPayload()
    {
        Assert.False(EmvQrCode.TryParse(null, out _, out string? error));
        Assert.NotNull(error);
        Assert.Throws<System.ArgumentNullException>(() => EmvQrCode.Parse(null!));
    }

    [Theory]
    [InlineData("000201", "010213", "must be 11")]
    [InlineData("000201", "5203581", "four-digit")]
    [InlineData("000201", "5302VN", "three-digit")]
    [InlineData("000201", "54030.0", "positive amount")]
    [InlineData("000201", "5802vn", "country code")]
    [InlineData("000202", "", "payload format indicator")]
    public void ValidatesWellKnownFields(string head, string extra, string expectedMessage)
    {
        string body = head + "26150011com.example" + extra + "6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.Contains(expectedMessage, error, System.StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresAMerchantAccount()
    {
        string body = "0002015802VN6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.Contains("merchant account", error, System.StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsDuplicateIds()
    {
        string body = "000201" + "26150011com.example" + "5802VN5802VN" + "6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.Contains("more than once", error, System.StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsLengthOverflow()
    {
        string body = "000201" + "26150011com.example" + "5999short" + "6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.Contains("does not fit", error, System.StringComparison.Ordinal);
    }

    [Fact]
    public void BrokenMerchantTemplateIsAnError()
    {
        string body = "000201" + "2605ab123" + "6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        Assert.False(EmvQrCode.TryParse(payload, out _, out string? error));
        Assert.StartsWith("Template 26", error, System.StringComparison.Ordinal);
    }

    [Fact]
    public void UnreservedTemplatesMayHoldOpaqueData()
    {
        string body = "000201" + "26150011com.example" + "8005hello" + "6304";
        string payload = body + Crc16.ToHex(Crc16.Compute(body));
        EmvQrCode code = EmvQrCode.Parse(payload);
        DataObject? custom = code.Find("80");
        Assert.NotNull(custom);
        Assert.False(custom.IsTemplate);
        Assert.Equal("hello", custom.Value);
    }
}
