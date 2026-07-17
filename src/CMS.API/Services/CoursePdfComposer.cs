using CMS.API.Infrastructure;
using CMS.API.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CMS.API.Services;

public interface ICoursePdfComposer
{
    /// <summary>
    /// Composes the external-facing one-pager and returns the PDF bytes. The course row carries N-N
    /// pkids only, so the caller passes the already-resolved certification / job-category labels.
    /// <paramref name="qrPng"/> is the QR to the public page, or empty for an unpublished course
    /// (whose public page would 404), in which case the QR is omitted.
    /// </summary>
    byte[] Compose(
        Course course,
        IReadOnlyList<string> certLabels,
        IReadOnlyList<string> jobLabels,
        byte[] qrPng);
}

/// <summary>
/// Composes the course-detail "Save as PDF" one-pager with QuestPDF. Deliberately NON-THROWING on
/// expected inputs: long free-text is truncated (see <see cref="MaxLongTextChars"/>) so a very long
/// Outline/Objective can't balloon the handout or trip a QuestPDF layout exception at render — this
/// branch has no safe-500 middleware, so a render throw would leak a raw 500.
/// </summary>
public sealed class CoursePdfComposer : ICoursePdfComposer
{
    // Long columns are nvarchar(4000)/nvarchar(max). Cap each field on the page and cut on a line
    // (or, failing that, a space) boundary with an ellipsis, preserving the meaningful newlines.
    private const int MaxLongTextChars = 900;

    private static readonly string Accent = Colors.Blue.Darken2;

    public byte[] Compose(
        Course course,
        IReadOnlyList<string> certLabels,
        IReadOnlyList<string> jobLabels,
        byte[] qrPng)
    {
        var c = course;

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(t => t
                    .FontFamily(PdfSetup.ChineseFontFamily)
                    .FontSize(10)
                    .LineHeight(1.35f)
                    .FontColor(Colors.Grey.Darken4));

                page.Header().Element(e => Header(e, c));

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(14);
                    BasicInfo(col, c, qrPng);
                    Chips(col, "認證", certLabels);
                    Chips(col, "職務類別", jobLabels);
                    LongText(col, c);
                });

                page.Footer().PaddingTop(6).AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Medium));
                    t.Span("uuu.com.tw");
                    t.Span("　·　課程簡介");
                });
            });
        }).GeneratePdf();
    }

    private static void Header(IContainer container, Course c)
    {
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingBottom(10).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("uuu.com.tw").FontSize(15).Bold().FontColor(Accent);
                col.Item().PaddingTop(4).Text(c.Title).FontSize(18).SemiBold();
                if (!string.IsNullOrWhiteSpace(c.OfficialTitle))
                    col.Item().Text(c.OfficialTitle!).FontSize(11).FontColor(Colors.Grey.Darken1);
            });
        });
    }

    private static void BasicInfo(ColumnDescriptor col, Course c, byte[] qr)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Column(info =>
            {
                info.Spacing(5);
                Field(info, "簡介代碼", c.CourseId);
                Field(info, "原廠", c.PartnerName);
                Field(info, "課程群組", c.CourseGroupDescription);
                Field(info, "上架狀態", c.PublishStatusDescription);
                Field(info, "時數", $"{c.Hour} 小時");
                Field(info, "定價", $"NT$ {c.ListPrice:N0}");
                Field(info, "點數", c.LearningCredit.ToString("0.#"));
                Field(info, "課程期間", $"{c.ScheduleOn:yyyy/MM/dd} – {c.ScheduleOff:yyyy/MM/dd}");
            });

            // Empty QR (unpublished course) → omit the block entirely.
            if (qr.Length > 0)
            {
                row.ConstantItem(128).AlignTop().Column(qrCol =>
                {
                    qrCol.Item().AlignRight().Width(120).Image(qr);
                    qrCol.Item().PaddingTop(2).AlignRight().Width(120).AlignCenter()
                        .Text(c.CourseId).FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            }
        });
    }

    private static void Field(ColumnDescriptor col, string label, string? value)
    {
        // Empty-field behaviour: omit the row entirely rather than printing a bare label.
        if (string.IsNullOrWhiteSpace(value)) return;

        col.Item().Row(row =>
        {
            row.ConstantItem(72).Text(label).SemiBold().FontColor(Colors.Grey.Darken2);
            row.RelativeItem().Text(value);
        });
    }

    private static void Chips(ColumnDescriptor col, string heading, IReadOnlyList<string> labels)
    {
        if (labels.Count == 0) return; // omit an empty section

        col.Item().Column(section =>
        {
            SectionHeading(section, heading);
            section.Item().PaddingTop(5).Inlined(inlined =>
            {
                inlined.Spacing(6);
                foreach (var label in labels)
                    inlined.Item()
                        .Background(Colors.Grey.Lighten3).PaddingHorizontal(8).PaddingVertical(3)
                        .Text(label).FontSize(9);
            });
        });
    }

    private static void LongText(ColumnDescriptor col, Course c)
    {
        (string Heading, string? Value)[] sections =
        [
            ("課程目標", c.Objective),
            ("適合對象", c.Target),
            ("課程大綱", c.Outline),
            ("考試／認證說明", c.TowardCertOrExam),
        ];

        foreach (var (heading, value) in sections)
        {
            var text = Truncate(value);
            if (text is null) continue; // omit an empty section

            col.Item().Column(section =>
            {
                SectionHeading(section, heading);
                section.Item().PaddingTop(3).Text(text);
            });
        }
    }

    private static void SectionHeading(ColumnDescriptor col, string heading) =>
        col.Item().Text(heading).FontSize(12).SemiBold().FontColor(Accent);

    /// <summary>
    /// Trims and caps a long-text field. Returns null for blank input (so the caller omits the
    /// section). Cuts on a newline boundary where possible, else a space, and appends an ellipsis —
    /// never leaves a dangling half-line that could overflow the page.
    /// </summary>
    internal static string? Truncate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var trimmed = value.Trim();
        if (trimmed.Length <= MaxLongTextChars) return trimmed;

        var cut = trimmed[..MaxLongTextChars];
        var boundary = cut.LastIndexOf('\n');
        if (boundary < MaxLongTextChars / 2) boundary = cut.LastIndexOf(' ');
        if (boundary > 0) cut = cut[..boundary];
        return cut.TrimEnd() + "…";
    }
}
