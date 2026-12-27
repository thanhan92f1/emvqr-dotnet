using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EmvQr;

/// <summary>
/// Builds an EMVCo merchant-presented QR payload. Data objects are written in
/// ascending ID order with the payload format indicator first and the CRC
/// last.
/// </summary>
public sealed class EmvQrBuilder
{
    private readonly SortedDictionary<string, DataObject> _objects = new(StringComparer.Ordinal);

    /// <summary>Creates a builder with the payload format indicator already set.</summary>
    public EmvQrBuilder()
    {
        Set(DataObject.Primitive("00", "01"));
    }

    /// <summary>Adds or replaces a data object.</summary>
    /// <param name="dataObject">The object to add. IDs 00 and 63 are managed by the builder.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder Set(DataObject dataObject)
    {
        ArgumentNullException.ThrowIfNull(dataObject);
        if (dataObject.Id == "63")
        {
            throw new ArgumentException("The CRC (63) is computed by Build().", nameof(dataObject));
        }

        _objects[dataObject.Id] = dataObject;
        return this;
    }

    /// <summary>Sets data object 01.</summary>
    /// <param name="method">Static or dynamic.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder PointOfInitiation(PointOfInitiation method)
    {
        if (method is not (EmvQr.PointOfInitiation.StaticCode or EmvQr.PointOfInitiation.DynamicCode))
        {
            throw new ArgumentOutOfRangeException(nameof(method), method, "Use StaticCode or DynamicCode.");
        }

        return Set(DataObject.Primitive("01", ((int)method).ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Adds a merchant account information template (IDs 26-51).</summary>
    /// <param name="id">Template ID between 26 and 51.</param>
    /// <param name="globallyUniqueIdentifier">Sub-object 00: the AID or reverse domain name of the scheme.</param>
    /// <param name="fields">Further sub-objects (01-99).</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder MerchantAccount(string id, string globallyUniqueIdentifier, params DataObject[] fields)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(fields);
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n is < 26 or > 51 || id.Length != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Merchant account templates use IDs 26 to 51.");
        }

        var children = new List<DataObject> { DataObject.Primitive("00", globallyUniqueIdentifier) };
        children.AddRange(fields);
        return Set(DataObject.Template(id, children.ToArray()));
    }

    /// <summary>Sets data object 52.</summary>
    /// <param name="mcc">Four-digit ISO 18245 merchant category code.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder MerchantCategoryCode(string mcc)
    {
        ArgumentNullException.ThrowIfNull(mcc);
        if (mcc.Length != 4 || !EmvQrCode.IsDigits(mcc))
        {
            throw new ArgumentException("The merchant category code must be four digits.", nameof(mcc));
        }

        return Set(DataObject.Primitive("52", mcc));
    }

    /// <summary>Sets data object 53.</summary>
    /// <param name="numericCode">ISO 4217 numeric code, for example 704 for VND or 840 for USD.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder Currency(int numericCode)
    {
        if (numericCode is < 1 or > 999)
        {
            throw new ArgumentOutOfRangeException(nameof(numericCode), numericCode, "ISO 4217 numeric codes have three digits.");
        }

        return Set(DataObject.Primitive("53", numericCode.ToString("D3", CultureInfo.InvariantCulture)));
    }

    /// <summary>Sets data object 54.</summary>
    /// <param name="amount">A positive amount; trailing zeros after the decimal point are dropped.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder Amount(decimal amount)
    {
        string text = FormatAmount(amount);
        if (!EmvQrCode.IsAmount(text))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount must be positive and fit in 13 characters.");
        }

        return Set(DataObject.Primitive("54", text));
    }

    /// <summary>Sets data object 58.</summary>
    /// <param name="countryCode">ISO 3166-1 alpha-2 code such as VN.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder CountryCode(string countryCode)
    {
        ArgumentNullException.ThrowIfNull(countryCode);
        string upper = countryCode.ToUpperInvariant();
        if (upper.Length != 2 || !char.IsAsciiLetterUpper(upper[0]) || !char.IsAsciiLetterUpper(upper[1]))
        {
            throw new ArgumentException("The country code must be two letters.", nameof(countryCode));
        }

        return Set(DataObject.Primitive("58", upper));
    }

    /// <summary>Sets data object 59.</summary>
    /// <param name="name">At most 25 characters.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder MerchantName(string name) => SetText("59", name, 25, nameof(name));

    /// <summary>Sets data object 60.</summary>
    /// <param name="city">At most 15 characters.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder MerchantCity(string city) => SetText("60", city, 15, nameof(city));

    /// <summary>Sets data object 61.</summary>
    /// <param name="postalCode">At most 10 characters.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder PostalCode(string postalCode) => SetText("61", postalCode, 10, nameof(postalCode));

    /// <summary>Sets the additional data field template (62).</summary>
    /// <param name="fields">Sub-objects such as 01 bill number, 05 reference label, 07 terminal label, 08 purpose.</param>
    /// <returns>This builder.</returns>
    public EmvQrBuilder AdditionalData(params DataObject[] fields) => Set(DataObject.Template("62", fields));

    /// <summary>Encodes the payload and appends the CRC.</summary>
    /// <returns>The text to put into the QR code.</returns>
    public string Build()
    {
        bool hasAccount = false;
        foreach (string id in _objects.Keys)
        {
            int n = int.Parse(id, NumberStyles.None, CultureInfo.InvariantCulture);
            hasAccount |= n is >= 2 and <= 51;
        }

        if (!hasAccount)
        {
            throw new InvalidOperationException("Add at least one merchant account information object (IDs 02-51).");
        }

        var sb = new StringBuilder();
        foreach (DataObject o in _objects.Values)
        {
            sb.Append(o.Encode());
        }

        sb.Append("6304");
        string body = sb.ToString();
        return body + Crc16.ToHex(Crc16.Compute(body));
    }

    internal static string FormatAmount(decimal amount)
    {
        string text = amount.ToString("0.############", CultureInfo.InvariantCulture);
        return text;
    }

    private EmvQrBuilder SetText(string id, string value, int max, string paramName)
    {
        ArgumentNullException.ThrowIfNull(value, paramName);
        if (value.Length == 0 || value.Length > max)
        {
            throw new ArgumentException($"The value must have 1 to {max} characters.", paramName);
        }

        return Set(DataObject.Primitive(id, value));
    }
}
