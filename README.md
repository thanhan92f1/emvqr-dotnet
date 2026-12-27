# EmvQr

[![CI](https://github.com/thanhan92f1/emvqr-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/thanhan92f1/emvqr-dotnet/actions/workflows/ci.yml)

Parse, validate and build **EMVCo merchant-presented QR codes** in .NET, the
TLV-plus-CRC payload behind VietQR, PromptPay, DuitNow, QRIS, QR Ph, SGQR,
NETS, UPI-style merchant QRs and many wallet stickers. Includes helpers for
**VietQR** (Napas 247) bank-transfer codes.

```csharp
using EmvQr;

// A VietQR code for a 50,000 VND transfer to account 0123456789 at the bank
// with BIN 970436. Diacritics are stripped because banking apps reject them.
string payload = VietQr.CreateTransfer("970436", "0123456789", 50000m, "Thanh toán đơn hàng 123");
// 00020101021238540010A000000727...62270823Thanh toan don hang 1236304698E

VietQrTransfer t = VietQr.Parse(payload);
Console.WriteLine($"{t.BankBin} {t.AccountNumber} {t.Amount} {t.Message}");
```

Render the payload with any QR library (QRCoder, ZXing.Net, SkiaSharp...);
EmvQr only produces and reads the text.

## Why

Every shop that shows a "scan to pay" code needs to generate the payload,
and every reconciliation job or support tool needs to read one back. The
format is simple but easy to get subtly wrong: lengths are counted per data
object, templates nest, the CRC covers its own tag, and amounts, currency
and country codes have strict shapes. A wrong CRC or an over-long merchant
name gives a code that some banking apps accept and others reject.

EmvQr is small, dependency-free, AOT-compatible and tested against payloads
whose CRCs were computed independently, so you can drop it into an
ASP.NET checkout, a POS app or a back-office tool.

## Install

The package is attached to each [GitHub release](https://github.com/thanhan92f1/emvqr-dotnet/releases)
(`EmvQr.<version>.nupkg` plus `SHA256SUMS`); it is not on nuget.org yet.
Put the file in a folder and add it as a package source:

```sh
dotnet nuget add source ./packages --name local
dotnet add package EmvQr --version 0.1.0
```

Requires .NET 8 or newer.

## Reading any EMVCo QR

```csharp
if (EmvQrCode.TryParse(text, out EmvQrCode? code, out string? error))
{
    Console.WriteLine(code.MerchantName);        // 59
    Console.WriteLine(code.CurrencyCode);        // 53, e.g. "704"
    Console.WriteLine(code.Amount);              // 54, decimal?
    Console.WriteLine(code.PointOfInitiation);   // StaticCode / DynamicCode
    foreach (DataObject account in code.MerchantAccounts)   // 02-51
    {
        Console.WriteLine($"{account.Id}: {account.Find("00")?.Value}");
    }
}
else
{
    Console.WriteLine(error);   // e.g. "CRC mismatch: the payload says 0000, the content gives A047."
}
```

Validation covers: CRC, TLV structure and lengths, duplicate IDs, payload
format indicator first and CRC last, at least one merchant account object,
and the shape of fields 01, 52, 53, 54, 55, 58, 59 and 60. Templates 26-51,
62 and 64 are parsed into `Children`; 80-99 are parsed when they contain
TLV data and kept opaque otherwise.

## Building any EMVCo QR

```csharp
string payload = new EmvQrBuilder()
    .PointOfInitiation(PointOfInitiation.DynamicCode)
    .MerchantAccount("26", "com.example.pay", DataObject.Primitive("01", "MERCHANT-42"))
    .MerchantCategoryCode("5812")
    .Currency(840)
    .Amount(12.50m)
    .CountryCode("US")
    .MerchantName("Example Cafe")
    .MerchantCity("Springfield")
    .AdditionalData(DataObject.Primitive("01", "INV-1001"))
    .Build();   // objects sorted by ID, CRC appended
```

## VietQR

`VietQr.CreateTransfer(bankBin, accountNumber, amount?, message?, target)`
writes template 38 with the Napas AID `A000000727`, the beneficiary BIN and
account (or card with `VietQrTarget.Card`), currency 704 and country VN. With
an amount the code is dynamic (`12`), without one static (`11`). The message
goes into 62-08 after `VietQr.RemoveDiacritics`.

`VietQr.Parse` / `VietQr.TryParse` return the BIN, account, target, amount,
message and point of initiation of codes produced by Vietnamese banks.

Bank BINs are not bundled: they change as banks merge and new ones join, so
take them from Napas's published list or from your bank.

## Limitations

* Only merchant-presented mode. Consumer-presented mode (the BER-TLV codes
  shown by a wallet at a POS) is a different format.
* Lengths are counted in UTF-16 code units. That matches the specification
  for the Latin-script fields used in practice; text with characters outside
  the Basic Multilingual Plane in template 64 is not handled specially.
* The library does not check scheme-specific rules beyond VietQR (for
  example which IDs a given national scheme requires).
* A valid payload says nothing about whether the account exists or the
  merchant is genuine; QR codes can be swapped by fraudsters. Show the
  decoded beneficiary to the payer.

## License

MIT, see [LICENSE](LICENSE).
