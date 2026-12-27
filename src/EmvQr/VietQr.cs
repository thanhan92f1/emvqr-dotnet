using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace EmvQr;

/// <summary>Where a VietQR transfer is credited.</summary>
public enum VietQrTarget
{
    /// <summary>A bank account (service code <c>QRIBFTTA</c>).</summary>
    Account = 0,

    /// <summary>A card number (service code <c>QRIBFTTC</c>).</summary>
    Card = 1,
}

/// <summary>The transfer details carried by a VietQR code.</summary>
public sealed class VietQrTransfer
{
    internal VietQrTransfer(string bankBin, string accountNumber, VietQrTarget target, decimal? amount, string? message, PointOfInitiation pointOfInitiation)
    {
        BankBin = bankBin;
        AccountNumber = accountNumber;
        Target = target;
        Amount = amount;
        Message = message;
        PointOfInitiation = pointOfInitiation;
    }

    /// <summary>The six-digit bank identification number (acquirer ID) registered with Napas.</summary>
    public string BankBin { get; }

    /// <summary>The beneficiary account or card number.</summary>
    public string AccountNumber { get; }

    /// <summary>Whether <see cref="AccountNumber"/> is an account or a card.</summary>
    public VietQrTarget Target { get; }

    /// <summary>The amount in đồng, if the code fixes one.</summary>
    public decimal? Amount { get; }

    /// <summary>The transfer message (data object 62-08), if any.</summary>
    public string? Message { get; }

    /// <summary>Static (reusable) or dynamic (single payment) code.</summary>
    public PointOfInitiation PointOfInitiation { get; }
}

/// <summary>
/// Helpers for VietQR, the Napas profile of EMVCo QR used for instant bank
/// transfers in Vietnam: merchant account template 38 with the Napas AID
/// <c>A000000727</c>, the beneficiary bank BIN and account, and a service code.
/// </summary>
public static class VietQr
{
    /// <summary>The application identifier registered by Napas.</summary>
    public const string NapasAid = "A000000727";

    /// <summary>Service code for transfers to an account.</summary>
    public const string AccountService = "QRIBFTTA";

    /// <summary>Service code for transfers to a card.</summary>
    public const string CardService = "QRIBFTTC";

    /// <summary>Longest transfer message written by <see cref="CreateTransfer"/>.</summary>
    public const int MaxMessageLength = 25;

    private const int VndCurrency = 704;

    /// <summary>Builds a VietQR payload for a bank transfer.</summary>
    /// <param name="bankBin">Six-digit bank BIN, for example the one printed in the bank's own VietQR codes.</param>
    /// <param name="accountNumber">Beneficiary account (or card) number: 1 to 19 letters or digits.</param>
    /// <param name="amount">Optional whole amount in đồng. With an amount the code is dynamic (12), otherwise static (11).</param>
    /// <param name="message">Optional transfer message. Vietnamese diacritics are removed because banking apps reject them; at most 25 characters remain.</param>
    /// <param name="target">Account or card.</param>
    /// <returns>The payload to encode as a QR code.</returns>
    public static string CreateTransfer(string bankBin, string accountNumber, decimal? amount = null, string? message = null, VietQrTarget target = VietQrTarget.Account)
    {
        ArgumentNullException.ThrowIfNull(bankBin);
        ArgumentNullException.ThrowIfNull(accountNumber);
        if (bankBin.Length != 6 || !EmvQrCode.IsDigits(bankBin))
        {
            throw new ArgumentException("The bank BIN must be six digits.", nameof(bankBin));
        }

        if (accountNumber.Length is 0 or > 19 || !IsAlphanumeric(accountNumber))
        {
            throw new ArgumentException("The account number must be 1 to 19 letters or digits.", nameof(accountNumber));
        }

        var builder = new EmvQrBuilder()
            .PointOfInitiation(amount is null ? PointOfInitiation.StaticCode : PointOfInitiation.DynamicCode)
            .Set(DataObject.Template(
                "38",
                DataObject.Primitive("00", NapasAid),
                DataObject.Template("01", DataObject.Primitive("00", bankBin), DataObject.Primitive("01", accountNumber)),
                DataObject.Primitive("02", target == VietQrTarget.Card ? CardService : AccountService)))
            .Currency(VndCurrency)
            .CountryCode("VN");

        if (amount is { } a)
        {
            if (a <= 0 || a != decimal.Truncate(a))
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount must be a positive whole number of đồng.");
            }

            builder.Amount(a);
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            string clean = CleanMessage(message);
            if (clean.Length > MaxMessageLength)
            {
                throw new ArgumentException($"The message must be at most {MaxMessageLength} characters after removing diacritics.", nameof(message));
            }

            builder.AdditionalData(DataObject.Primitive("08", clean));
        }

        return builder.Build();
    }

    /// <summary>Parses a VietQR payload.</summary>
    /// <param name="payload">The text from the QR code.</param>
    /// <returns>The transfer details.</returns>
    /// <exception cref="EmvQrFormatException">The payload is not a valid VietQR code.</exception>
    public static VietQrTransfer Parse(string payload)
    {
        EmvQrCode code = EmvQrCode.Parse(payload);
        return FromCode(code, out string? error) ?? throw new EmvQrFormatException(error ?? "Not a VietQR code.");
    }

    /// <summary>Parses a VietQR payload without throwing.</summary>
    /// <param name="payload">The text from the QR code.</param>
    /// <param name="transfer">The transfer details when the method returns <c>true</c>.</param>
    /// <returns>Whether the payload is a valid VietQR code.</returns>
    public static bool TryParse(string? payload, [NotNullWhen(true)] out VietQrTransfer? transfer)
    {
        transfer = null;
        if (!EmvQrCode.TryParse(payload, out EmvQrCode? code, out _))
        {
            return false;
        }

        transfer = FromCode(code, out _);
        return transfer is not null;
    }

    /// <summary>
    /// Removes Vietnamese diacritics (and other combining marks), maps đ/Đ to
    /// d/D and collapses whitespace, e.g. "Thanh toán đơn hàng" becomes
    /// "Thanh toan don hang".
    /// </summary>
    /// <param name="text">The text to clean.</param>
    /// <returns>Printable ASCII text.</returns>
    public static string RemoveDiacritics(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        bool lastWasSpace = false;
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            char mapped = c switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                _ => c,
            };
            if (char.IsWhiteSpace(mapped))
            {
                if (!lastWasSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            if (mapped is >= ' ' and <= '~')
            {
                sb.Append(mapped);
                lastWasSpace = false;
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static string CleanMessage(string message) => RemoveDiacritics(message);

    private static bool IsAlphanumeric(string s)
    {
        foreach (char c in s)
        {
            if (!char.IsAsciiLetterOrDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static VietQrTransfer? FromCode(EmvQrCode code, out string? error)
    {
        DataObject? account = code.Find("38");
        if (account is null || account.Find("00")?.Value != NapasAid)
        {
            error = "The payload has no Napas merchant account template (38 with AID A000000727).";
            return null;
        }

        DataObject? beneficiary = account.Find("01");
        var inner = beneficiary is null ? null : EmvQrCode.TryParseNested(beneficiary.Value);
        string? bin = null;
        string? number = null;
        if (inner is not null)
        {
            foreach (DataObject o in inner)
            {
                if (o.Id == "00")
                {
                    bin = o.Value;
                }
                else if (o.Id == "01")
                {
                    number = o.Value;
                }
            }
        }

        if (bin is null || number is null)
        {
            error = "Template 38-01 must contain the bank BIN (00) and the account number (01).";
            return null;
        }

        VietQrTarget target = account.Find("02")?.Value switch
        {
            CardService => VietQrTarget.Card,
            _ => VietQrTarget.Account,
        };

        error = null;
        return new VietQrTransfer(bin, number, target, code.Amount, code.Purpose, code.PointOfInitiation);
    }
}
