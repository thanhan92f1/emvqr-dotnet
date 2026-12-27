using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EmvQr;

/// <summary>
/// One EMVCo data object: a two-digit ID, a two-digit length and a value.
/// Template objects (IDs 26-51, 62, 64 and 80-99) also expose their nested
/// data objects in <see cref="Children"/>.
/// </summary>
public sealed class DataObject
{
    private static readonly IReadOnlyList<DataObject> NoChildren = Array.Empty<DataObject>();

    private DataObject(string id, string value, IReadOnlyList<DataObject> children)
    {
        Id = id;
        Value = value;
        Children = children;
    }

    /// <summary>The two-digit ID, for example <c>"59"</c>.</summary>
    public string Id { get; }

    /// <summary>The raw value. For a template this is the encoded children.</summary>
    public string Value { get; }

    /// <summary>Nested data objects of a template; empty for primitive objects.</summary>
    public IReadOnlyList<DataObject> Children { get; }

    /// <summary>Whether this object is a template with nested data objects.</summary>
    public bool IsTemplate => Children.Count > 0;

    /// <summary>Creates a primitive data object.</summary>
    /// <param name="id">Two-digit ID, 00 to 99.</param>
    /// <param name="value">Value of 1 to 99 characters.</param>
    /// <returns>The data object.</returns>
    public static DataObject Primitive(string id, string value)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(value);
        ValidateLength(id, value);
        return new DataObject(id, value, NoChildren);
    }

    /// <summary>Creates a template whose value is the encoding of <paramref name="children"/>.</summary>
    /// <param name="id">Two-digit ID, 00 to 99.</param>
    /// <param name="children">Nested data objects (at least one, IDs unique).</param>
    /// <returns>The data object.</returns>
    public static DataObject Template(string id, params DataObject[] children)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(children);
        if (children.Length == 0)
        {
            throw new ArgumentException("A template needs at least one data object.", nameof(children));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (DataObject child in children)
        {
            ArgumentNullException.ThrowIfNull(child, nameof(children));
            if (!seen.Add(child.Id))
            {
                throw new ArgumentException($"Data object {child.Id} appears twice in template {id}.", nameof(children));
            }

            sb.Append(child.Encode());
        }

        string value = sb.ToString();
        ValidateLength(id, value);
        return new DataObject(id, value, Array.AsReadOnly((DataObject[])children.Clone()));
    }

    /// <summary>Returns the first child with the given ID, or <c>null</c>.</summary>
    /// <param name="id">Two-digit ID.</param>
    /// <returns>The child, or <c>null</c>.</returns>
    public DataObject? Find(string id)
    {
        foreach (DataObject child in Children)
        {
            if (child.Id == id)
            {
                return child;
            }
        }

        return null;
    }

    /// <summary>Encodes the object as ID, length and value.</summary>
    /// <returns>For example <c>"5802VN"</c>.</returns>
    public string Encode() => Id + Value.Length.ToString("D2", CultureInfo.InvariantCulture) + Value;

    /// <inheritdoc />
    public override string ToString() => Encode();

    internal static DataObject Parsed(string id, string value, IReadOnlyList<DataObject>? children) =>
        new(id, value, children ?? NoChildren);

    internal static bool IsTemplateId(int id) => id is (>= 26 and <= 51) or 62 or 64 or (>= 80 and <= 99);

    private static void ValidateId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.Length != 2 || !char.IsAsciiDigit(id[0]) || !char.IsAsciiDigit(id[1]))
        {
            throw new ArgumentException($"Data object ID must be two digits, got \"{id}\".", nameof(id));
        }
    }

    private static void ValidateLength(string id, string value)
    {
        if (value.Length is 0 or > 99)
        {
            throw new ArgumentException($"Data object {id} must have 1 to 99 characters, got {value.Length}.", nameof(value));
        }
    }
}
