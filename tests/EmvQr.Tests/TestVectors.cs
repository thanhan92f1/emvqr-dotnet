namespace EmvQr.Tests;

/// <summary>Payloads whose CRCs were computed independently of this library.</summary>
internal static class TestVectors
{
    public const string VietQrWithAmount =
        "00020101021238540010A00000072701240006970436011001234567890208QRIBFTTA"
        + "53037045405500005802VN62270823Thanh toan don hang 1236304698E";

    public const string VietQrStaticCard =
        "00020101021138600010A00000072701300006970415011697041500000000000208QRIBFTTC"
        + "53037045802VN630418BE";

    public const string Merchant =
        "00020101021126340015com.example.pay0111MERCHANT-42520458125303840540412.5"
        + "5802US5912Example Cafe6011Springfield62180108INV-10010702T16304A047";
}
