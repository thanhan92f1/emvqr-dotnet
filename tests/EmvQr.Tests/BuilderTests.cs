using System;
using EmvQr;
using Xunit;

namespace EmvQr.Tests;

public class BuilderTests
{
    [Fact]
    public void BuildsTheMerchantVector()
    {
        string payload = new EmvQrBuilder()
            .PointOfInitiation(PointOfInitiation.StaticCode)
            .MerchantAccount("26", "com.example.pay", DataObject.Primitive("01", "MERCHANT-42"))
            .MerchantCategoryCode("5812")
            .Currency(840)
            .Amount(12.50m)
            .CountryCode("us")
            .MerchantName("Example Cafe")
            .MerchantCity("Springfield")
            .AdditionalData(DataObject.Primitive("01", "INV-1001"), DataObject.Primitive("07", "T1"))
            .Build();

        Assert.Equal(TestVectors.Merchant, payload);
    }

    [Fact]
    public void ObjectsAreWrittenInIdOrderRegardlessOfCallOrder()
    {
        string a = new EmvQrBuilder()
            .CountryCode("VN")
            .Currency(704)
            .MerchantAccount("26", "com.example")
            .Build();
        string b = new EmvQrBuilder()
            .MerchantAccount("26", "com.example")
            .Currency(704)
            .CountryCode("VN")
            .Build();
        Assert.Equal(a, b);
        Assert.StartsWith("000201", a, StringComparison.Ordinal);
        Assert.True(EmvQrCode.TryParse(a, out _, out _));
    }

    [Fact]
    public void SetReplacesExistingObjects()
    {
        string payload = new EmvQrBuilder()
            .MerchantAccount("26", "com.example")
            .MerchantName("First")
            .MerchantName("Second")
            .Build();
        Assert.Equal("Second", EmvQrCode.Parse(payload).MerchantName);
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("1.50", "1.5")]
    [InlineData("50000", "50000")]
    [InlineData("0.01", "0.01")]
    public void AmountsAreFormattedCompactly(string input, string expected)
    {
        decimal amount = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        string payload = new EmvQrBuilder().MerchantAccount("26", "com.example").Amount(amount).Build();
        Assert.Equal(expected, EmvQrCode.Parse(payload).Find("54")?.Value);
    }

    [Fact]
    public void RejectsInvalidValues()
    {
        var b = new EmvQrBuilder();
        Assert.Throws<ArgumentOutOfRangeException>(() => b.Amount(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.Amount(-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.Amount(12345678901234m));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.Currency(1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.MerchantAccount("25", "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.MerchantAccount("52", "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => b.PointOfInitiation(PointOfInitiation.Unspecified));
        Assert.Throws<ArgumentException>(() => b.MerchantCategoryCode("58"));
        Assert.Throws<ArgumentException>(() => b.CountryCode("VNM"));
        Assert.Throws<ArgumentException>(() => b.MerchantName(new string('x', 26)));
        Assert.Throws<ArgumentException>(() => b.MerchantCity(string.Empty));
        Assert.Throws<ArgumentException>(() => b.Set(DataObject.Primitive("63", "ABCD")));
        Assert.Throws<InvalidOperationException>(() => new EmvQrBuilder().Build());
    }

    [Fact]
    public void DataObjectValidation()
    {
        Assert.Throws<ArgumentException>(() => DataObject.Primitive("1", "x"));
        Assert.Throws<ArgumentException>(() => DataObject.Primitive("ab", "x"));
        Assert.Throws<ArgumentException>(() => DataObject.Primitive("01", string.Empty));
        Assert.Throws<ArgumentException>(() => DataObject.Primitive("01", new string('x', 100)));
        Assert.Throws<ArgumentException>(() => DataObject.Template("62"));
        Assert.Throws<ArgumentException>(() =>
            DataObject.Template("62", DataObject.Primitive("01", "a"), DataObject.Primitive("01", "b")));

        DataObject t = DataObject.Template("62", DataObject.Primitive("05", "REF"));
        Assert.Equal("62070503REF", t.Encode());
        Assert.Equal("62070503REF", t.ToString());
        Assert.Equal("REF", t.Find("05")?.Value);
        Assert.Null(t.Find("06"));
    }
}
