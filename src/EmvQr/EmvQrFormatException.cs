using System;

namespace EmvQr;

/// <summary>Thrown when a payload is not a valid EMVCo QR code.</summary>
public class EmvQrFormatException : FormatException
{
    /// <summary>Creates the exception with a default message.</summary>
    public EmvQrFormatException()
        : base("The payload is not a valid EMVCo QR code.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What is wrong with the payload.</param>
    public EmvQrFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and an inner exception.</summary>
    /// <param name="message">What is wrong with the payload.</param>
    /// <param name="innerException">The underlying error.</param>
    public EmvQrFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
