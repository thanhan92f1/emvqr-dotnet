using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace EmvQr;

/// <summary>
/// A parsed EMVCo merchant-presented QR code ("EMV QR Code Specification for
/// Payment Systems: Merchant-Presented Mode").
/// </summary>
public sealed class EmvQrCode
{
    private readonly Dictionary<string, DataObject> _byId;

    private EmvQrCode(string payload, List<DataObject> objects)
    {
        Payload = payload;
        DataObjects = objects.AsReadOnly();
        _byId = new Dictionary<string, DataObject>(StringComparer.Ordinal);
        var accounts = new List<DataObject>();
        foreach (DataObject o in objects)
        {
            _byId[o.Id] = o;
            int id = int.Parse(o.Id, NumberStyles.None, CultureInfo.InvariantCulture);
            if (id is >= 2 and <= 51)
            {
                accounts.Add(o);
            }
        }

        MerchantAccounts = accounts.AsReadOnly();
    }

    /// <summary>The original payload.</summary>
    public string Payload { get; }

    /// <summary>Every top-level data object in payload order.</summary>
    public IReadOnlyList<DataObject> DataObjects { get; }

    /// <summary>Merchant account information objects (IDs 02-51).</summary>
    public IReadOnlyList<DataObject> MerchantAccounts { get; }

    /// <summary>Data object 01.</summary>
    public PointOfInitiation PointOfInitiation => Value("01") switch
    {
        "11" => PointOfInitiation.StaticCode,
        "12" => PointOfInitiation.DynamicCode,
        _ => PointOfInitiation.Unspecified,
    };

    /// <summary>Data object 52, the ISO 18245 merchant category code.</summary>
    public string? MerchantCategoryCode => Value("52");

    /// <summary>Data object 53, the ISO 4217 numeric currency code (704 = VND).</summary>
    public string? CurrencyCode => Value("53");

    /// <summary>Data object 54, the transaction amount.</summary>
    public decimal? Amount => Value("54") is { } s
        ? decimal.Parse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture)
        : null;

    /// <summary>Data object 58, the ISO 3166-1 alpha-2 country code.</summary>
    public string? CountryCode => Value("58");

    /// <summary>Data object 59.</summary>
    public string? MerchantName => Value("59");

    /// <summary>Data object 60.</summary>
    public string? MerchantCity => Value("60");

    /// <summary>Data object 61.</summary>
    public string? PostalCode => Value("61");

    /// <summary>Data object 62, the additional data field template.</summary>
    public DataObject? AdditionalData => Find("62");

    /// <summary>Data object 62-01, the bill number.</summary>
    public string? BillNumber => AdditionalData?.Find("01")?.Value;

    /// <summary>Data object 62-05, the reference label.</summary>
    public string? ReferenceLabel => AdditionalData?.Find("05")?.Value;

    /// <summary>Data object 62-07, the terminal label.</summary>
    public string? TerminalLabel => AdditionalData?.Find("07")?.Value;

    /// <summary>Data object 62-08, the purpose of transaction (the transfer message in VietQR).</summary>
    public string? Purpose => AdditionalData?.Find("08")?.Value;

    /// <summary>Data object 63, the CRC as four hexadecimal digits.</summary>
    public string Crc => Value("63") ?? string.Empty;

    /// <summary>Returns the top-level data object with the given ID, or <c>null</c>.</summary>
    /// <param name="id">Two-digit ID.</param>
    /// <returns>The data object, or <c>null</c>.</returns>
    public DataObject? Find(string id) => _byId.TryGetValue(id, out DataObject? o) ? o : null;

    /// <summary>Parses and validates a payload.</summary>
    /// <param name="payload">The text encoded in the QR code.</param>
    /// <returns>The parsed code.</returns>
    /// <exception cref="EmvQrFormatException">The payload is malformed or its CRC is wrong.</exception>
    public static EmvQrCode Parse(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        string? error = TryParseCore(payload, out EmvQrCode? code);
        if (error is not null)
        {
            throw new EmvQrFormatException(error);
        }

        return code!;
    }

    /// <summary>Parses a payload without throwing.</summary>
    /// <param name="payload">The text encoded in the QR code.</param>
    /// <param name="code">The parsed code when the method returns <c>true</c>.</param>
    /// <param name="error">Why parsing failed when the method returns <c>false</c>.</param>
    /// <returns>Whether the payload is valid.</returns>
    public static bool TryParse(string? payload, [NotNullWhen(true)] out EmvQrCode? code, out string? error)
    {
        if (payload is null)
        {
            code = null;
            error = "The payload is null.";
            return false;
        }

        error = TryParseCore(payload, out code);
        return error is null;
    }

    private string? Value(string id) => Find(id)?.Value;

    private static string? TryParseCore(string payload, out EmvQrCode? code)
    {
        code = null;
        if (payload.Length < 12)
        {
            return "The payload is too short.";
        }

        int crcStart = payload.Length - 8;
        if (string.CompareOrdinal(payload, crcStart, "6304", 0, 4) != 0)
        {
            return "The payload must end with the CRC data object (6304 followed by four hexadecimal digits).";
        }

        string crcText = payload.Substring(payload.Length - 4);
        if (!ushort.TryParse(crcText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort crc))
        {
            return $"The CRC \"{crcText}\" is not hexadecimal.";
        }

        ushort expected = Crc16.Compute(payload.Substring(0, payload.Length - 4));
        if (crc != expected)
        {
            return $"CRC mismatch: the payload says {crcText}, the content gives {Crc16.ToHex(expected)}.";
        }

        string? error = ParseList(payload, 0, payload.Length, topLevel: true, out List<DataObject> objects);
        if (error is not null)
        {
            return error;
        }

        error = Validate(objects);
        if (error is not null)
        {
            return error;
        }

        code = new EmvQrCode(payload, objects);
        return null;
    }

    private static string? ParseList(string s, int start, int end, bool topLevel, out List<DataObject> objects)
    {
        objects = new List<DataObject>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int pos = start;
        while (pos < end)
        {
            if (end - pos < 4)
            {
                return $"Truncated data object at position {pos}.";
            }

            string id = s.Substring(pos, 2);
            string lengthText = s.Substring(pos + 2, 2);
            if (!IsDigits(id) || !IsDigits(lengthText))
            {
                return $"Expected a two-digit ID and length at position {pos}, found \"{id}{lengthText}\".";
            }

            int length = int.Parse(lengthText, NumberStyles.None, CultureInfo.InvariantCulture);
            if (length == 0 || pos + 4 + length > end)
            {
                return $"Data object {id} at position {pos} declares length {length}, which does not fit.";
            }

            if (!seen.Add(id))
            {
                return $"Data object {id} appears more than once.";
            }

            string value = s.Substring(pos + 4, length);
            List<DataObject>? children = null;
            int numericId = int.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture);
            if (topLevel && DataObject.IsTemplateId(numericId))
            {
                string? childError = ParseList(s, pos + 4, pos + 4 + length, topLevel: false, out List<DataObject> parsed);
                if (childError is null)
                {
                    children = parsed;
                }
                else if (numericId < 80)
                {
                    return $"Template {id}: {childError}";
                }
            }

            objects.Add(DataObject.Parsed(id, value, children?.AsReadOnly()));
            pos += 4 + length;
        }

        return null;
    }

    private static string? Validate(List<DataObject> objects)
    {
        if (objects[0].Id != "00" || objects[0].Value != "01")
        {
            return "The first data object must be the payload format indicator 000201.";
        }

        if (objects[^1].Id != "63")
        {
            return "The CRC (63) must be the last data object.";
        }

        bool hasAccount = false;
        foreach (DataObject o in objects)
        {
            int id = int.Parse(o.Id, NumberStyles.None, CultureInfo.InvariantCulture);
            if (id is >= 2 and <= 51)
            {
                hasAccount = true;
            }

            string v = o.Value;
            string? problem = o.Id switch
            {
                "01" when v is not ("11" or "12") => "must be 11 (static) or 12 (dynamic)",
                "52" when v.Length != 4 || !IsDigits(v) => "must be a four-digit merchant category code",
                "53" when v.Length != 3 || !IsDigits(v) => "must be a three-digit ISO 4217 numeric currency code",
                "54" when !IsAmount(v) => "must be a positive amount of at most 13 characters, like 50000 or 12.50",
                "55" when v is not ("01" or "02" or "03") => "must be 01, 02 or 03",
                "58" when v.Length != 2 || !char.IsAsciiLetterUpper(v[0]) || !char.IsAsciiLetterUpper(v[1]) => "must be a two-letter ISO 3166-1 country code",
                "59" when v.Length > 25 => "must be at most 25 characters",
                "60" when v.Length > 15 => "must be at most 15 characters",
                _ => null,
            };
            if (problem is not null)
            {
                return $"Data object {o.Id} (\"{v}\") {problem}.";
            }
        }

        return hasAccount ? null : "The payload has no merchant account information (IDs 02-51).";
    }

    internal static IReadOnlyList<DataObject>? TryParseNested(string value)
    {
        string? error = ParseList(value, 0, value.Length, topLevel: false, out List<DataObject> objects);
        return error is null ? objects.AsReadOnly() : null;
    }

    internal static bool IsDigits(string s)
    {
        foreach (char c in s)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return s.Length > 0;
    }

    internal static bool IsAmount(string s)
    {
        if (s.Length is 0 or > 13 || s[0] == '.' || s[^1] == '.')
        {
            return false;
        }

        int dots = 0;
        foreach (char c in s)
        {
            if (c == '.')
            {
                dots++;
            }
            else if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return dots <= 1 && decimal.Parse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) > 0;
    }
}
