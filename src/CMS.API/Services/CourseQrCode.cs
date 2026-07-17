using QRCoder;

namespace CMS.API.Services;

/// <summary>
/// Builds the QR code embedded in the course PDF. The QR points at the public course page — the
/// same target the on-screen QR uses — generated as a PNG via QRCoder's <see cref="PngByteQRCode"/>
/// (no System.Drawing/GDI dependency, which is fragile on the Windows host).
/// </summary>
public static class CourseQrCode
{
    /// <summary>
    /// The public course page on uuu.com.tw that the QR encodes.
    /// <para>
    /// KEEP IN SYNC with the client's <c>courseShowUrl()</c> (CMS.NG src/app/core/utils/qr.util.ts).
    /// A scanner only needs a URL that resolves, so byte-for-byte parity with the client encoding is
    /// not chased — but the host and path shape must match, or the printed QR points somewhere else.
    /// </para>
    /// </summary>
    public static string PublicCourseUrl(int pkid, string courseId)
        => $"https://www.uuu.com.tw/Course/Show/{pkid}/{Uri.EscapeDataString(courseId)}";

    /// <summary>Renders <paramref name="text"/> as a PNG QR code (ECC level M, matching the client).</summary>
    public static byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(20);
    }
}
