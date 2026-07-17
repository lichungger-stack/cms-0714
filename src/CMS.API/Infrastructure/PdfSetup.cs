using System.Reflection;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace CMS.API.Infrastructure;

/// <summary>
/// One-time QuestPDF startup wiring for the course-detail "Save as PDF" export. Sets the Community
/// license and registers the embedded Traditional-Chinese font. Both are process-global QuestPDF
/// statics — call <see cref="ConfigureQuestPdf"/> exactly once at startup, before the first render.
/// </summary>
public static class PdfSetup
{
    /// <summary>
    /// The font family the PDF composer must select with <c>.FontFamily(...)</c>. Matches the
    /// family name baked into the embedded font — SkiaSharp resolves glyphs by this name.
    /// </summary>
    public const string ChineseFontFamily = "Noto Sans TC";

    // <RootNamespace>.<folder-as-dots>.<file>. Kept in sync with the <EmbeddedResource> entries in
    // CMS.API.csproj — the startup assert below turns a rename mismatch into a fail-fast.
    private static readonly string[] FontResourceNames =
    [
        "CMS.API.Assets.Fonts.NotoSansTC-Regular.otf",
        "CMS.API.Assets.Fonts.NotoSansTC-Bold.otf",
    ];

    /// <summary>
    /// Sets the QuestPDF Community license and registers the embedded Noto Sans TC fonts (Regular +
    /// Bold). Throws if a font resource is missing so a mis-packaged build fails at startup rather
    /// than emitting tofu boxes (or a leaky 500) on the first PDF request.
    /// </summary>
    public static void ConfigureQuestPdf()
    {
        // Free for organizations under US$1M annual revenue (confirmed for this org). REQUIRED —
        // QuestPDF throws at first render if a license type is never assigned.
        QuestPDF.Settings.License = LicenseType.Community;

        foreach (var name in FontResourceNames)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                ?? throw new InvalidOperationException(
                    $"Embedded font '{name}' was not found — the course PDF cannot render " +
                    "Traditional Chinese. Check the <EmbeddedResource> entries in CMS.API.csproj.");
            FontManager.RegisterFont(stream);
        }
    }
}
