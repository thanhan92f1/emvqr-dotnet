namespace EmvQr;

/// <summary>Data object 01, Point of Initiation Method.</summary>
public enum PointOfInitiation
{
    /// <summary>Not present in the payload.</summary>
    Unspecified = 0,

    /// <summary><c>11</c>: the same code is shown for many payments (printed sticker).</summary>
    StaticCode = 11,

    /// <summary><c>12</c>: the code is generated for one payment, usually with an amount.</summary>
    DynamicCode = 12,
}
