using System;
using EmvQr;
using Xunit;

namespace EmvQr.Tests;

public class VietQrTests
{
    [Fact]
    public void CreatesADynamicTransfer()
    {
        string payload = VietQr.CreateTransfer("970436", "0123456789", 50000m, "Thanh toán đơn hàng 123");
        Assert.Equal(TestVectors.VietQrWithAmount, payload);
    }

    [Fact]
    public void CreatesAStaticCardTransfer()
    {
        string payload = VietQr.CreateTransfer("970415", "9704150000000000", target: VietQrTarget.Card);
        Assert.Equal(TestVectors.VietQrStaticCard, payload);
    }

    [Fact]
    public void ParsesTransfers()
    {
        VietQrTransfer t = VietQr.Parse(TestVectors.VietQrWithAmount);
        Assert.Equal("970436", t.BankBin);
        Assert.Equal("0123456789", t.AccountNumber);
        Assert.Equal(VietQrTarget.Account, t.Target);
        Assert.Equal(50000m, t.Amount);
        Assert.Equal("Thanh toan don hang 123", t.Message);
        Assert.Equal(PointOfInitiation.DynamicCode, t.PointOfInitiation);

        Assert.True(VietQr.TryParse(TestVectors.VietQrStaticCard, out VietQrTransfer? card));
        Assert.Equal(VietQrTarget.Card, card.Target);
        Assert.Null(card.Amount);
        Assert.Null(card.Message);
        Assert.Equal(PointOfInitiation.StaticCode, card.PointOfInitiation);
    }

    [Fact]
    public void NonVietQrCodesAreRejected()
    {
        Assert.False(VietQr.TryParse(TestVectors.Merchant, out VietQrTransfer? none));
        Assert.Null(none);
        Assert.False(VietQr.TryParse("garbage", out _));
        Assert.False(VietQr.TryParse(null, out _));
        Assert.Throws<EmvQrFormatException>(() => VietQr.Parse(TestVectors.Merchant));
    }

    [Fact]
    public void RoundTripsThroughTheGenericParser()
    {
        string payload = VietQr.CreateTransfer("970422", "ABC123", 1_250_000m, "Hoá đơn tháng 12");
        EmvQrCode code = EmvQrCode.Parse(payload);
        Assert.Equal("704", code.CurrencyCode);
        Assert.Equal("VN", code.CountryCode);
        Assert.Equal("Hoa don thang 12", code.Purpose);
        VietQrTransfer t = VietQr.Parse(payload);
        Assert.Equal("ABC123", t.AccountNumber);
        Assert.Equal(1_250_000m, t.Amount);
    }

    [Theory]
    [InlineData("Thanh toán đơn hàng", "Thanh toan don hang")]
    [InlineData("ĐẶNG VĂN Ưng", "DANG VAN Ung")]
    [InlineData("  nhiều   khoảng \t trắng  ", "nhieu khoang trang")]
    [InlineData("emoji 😀 removed", "emoji removed")]
    [InlineData("Phở bò", "Pho bo")]
    public void RemovesDiacritics(string input, string expected)
    {
        Assert.Equal(expected, VietQr.RemoveDiacritics(input));
    }

    [Fact]
    public void ValidatesInput()
    {
        Assert.Throws<ArgumentException>(() => VietQr.CreateTransfer("97043", "123"));
        Assert.Throws<ArgumentException>(() => VietQr.CreateTransfer("970436", string.Empty));
        Assert.Throws<ArgumentException>(() => VietQr.CreateTransfer("970436", "12345678901234567890"));
        Assert.Throws<ArgumentException>(() => VietQr.CreateTransfer("970436", "12-34"));
        Assert.Throws<ArgumentOutOfRangeException>(() => VietQr.CreateTransfer("970436", "123", 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => VietQr.CreateTransfer("970436", "123", 10.5m));
        Assert.Throws<ArgumentException>(() =>
            VietQr.CreateTransfer("970436", "123", message: new string('a', VietQr.MaxMessageLength + 1)));
    }

    [Fact]
    public void BlankMessageIsOmitted()
    {
        string payload = VietQr.CreateTransfer("970436", "123", message: "   ");
        Assert.Null(EmvQrCode.Parse(payload).AdditionalData);
    }
}
