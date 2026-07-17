using System.Text;
using CMS.API.Models;
using CMS.API.Services;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="CoursePdfComposer"/> and the QR helper — the real QuestPDF render, no
/// web host. Needs the shared <see cref="QuestPdfFixture"/> (license + font).
/// <para>
/// What these CANNOT prove: that Traditional-Chinese glyphs actually render (no tofu boxes), that
/// the output stays one page, and that the layout looks right. Those are verified by eye against a
/// real course — see the plan's manual-verification step. The "CJK bytes larger" check below is a
/// proxy that the font embedded, not a guarantee of correct glyphs.
/// </para>
/// </summary>
[Collection(QuestPdfCollection.Name)]
public class CoursePdfComposerTests
{
    private readonly ICoursePdfComposer _composer = new CoursePdfComposer();

    private static Course SampleCourse(string title = "Azure 系統管理", string? objective = null) => new()
    {
        Pkid = 1,
        Title = title,
        OfficialTitle = "Microsoft Azure Administrator",
        CourseId = "AZ-104",
        ProdCourseId = "P-AZ-104",
        FriendlyUrl = "az-104",
        PartnerName = "Microsoft",
        CourseGroupDescription = "微軟認證",
        PublishStatusDescription = "已上架",
        IsPublished = true,
        ScheduleOn = new DateOnly(2026, 1, 1),
        ScheduleOff = new DateOnly(2036, 1, 1),
        Hour = 35,
        ListPrice = 24000m,
        LearningCredit = 3.5m,
        Objective = objective,
    };

    // Calls the composer's positional signature with sensible label defaults; an omitted/empty QR
    // means an unpublished course (composer omits the QR block).
    private byte[] Compose(Course course, byte[]? qr = null, IReadOnlyList<string>? certs = null) =>
        _composer.Compose(course, certs ?? ["Microsoft — AZ-104"], ["系統管理"], qr ?? []);

    [Fact]
    public void Compose_returns_a_valid_non_empty_pdf()
    {
        var qr = CourseQrCode.Png(CourseQrCode.PublicCourseUrl(1, "AZ-104"));

        var bytes = Compose(SampleCourse(), qr);

        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 1000, "a rendered one-pager should be more than a stub");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Compose_works_without_a_qr_for_an_unpublished_course()
    {
        var course = SampleCourse();
        course.IsPublished = false;

        var bytes = Compose(course, qr: null);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Compose_embeds_cjk_glyphs_so_a_chinese_body_is_larger_than_an_ascii_one()
    {
        // Proxy for "the CJK font embedded": a body of distinct Chinese characters pulls more glyph
        // outlines into the PDF than an all-ASCII body of the same length. Not a guarantee glyphs
        // render correctly — that is a manual check — but it fails loudly if the font is dropped.
        var chinese = Compose(SampleCourse(objective: CjkParagraph()));
        var ascii = Compose(SampleCourse(title: "Azure Admin", objective: new string('a', 400)));

        Assert.True(chinese.Length > ascii.Length,
            $"CJK PDF ({chinese.Length} B) should exceed the ASCII PDF ({ascii.Length} B)");
    }

    [Fact]
    public void Compose_does_not_throw_on_a_very_long_field()
    {
        // Overflow must truncate, not crash: a fixed page + un-truncated long text can throw a
        // QuestPDF layout exception at render (and this branch has no safe-500 net).
        var course = SampleCourse(objective: string.Concat(Enumerable.Repeat(CjkParagraph(), 40)));

        var bytes = Compose(course);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    // ---- QR URL (load-bearing — the printed QR must resolve to the public page) ----

    [Fact]
    public void PublicCourseUrl_matches_the_client_shape_for_a_plain_course_id()
    {
        Assert.Equal(
            "https://www.uuu.com.tw/Course/Show/123/AZ-104",
            CourseQrCode.PublicCourseUrl(123, "AZ-104"));
    }

    [Fact]
    public void PublicCourseUrl_encodes_a_space_and_slash_in_the_course_id()
    {
        Assert.Equal(
            "https://www.uuu.com.tw/Course/Show/5/A%20B%2FC",
            CourseQrCode.PublicCourseUrl(5, "A B/C"));
    }

    // ---- Truncation ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Truncate_returns_null_for_blank_input(string? input)
    {
        Assert.Null(CoursePdfComposer.Truncate(input));
    }

    [Fact]
    public void Truncate_leaves_a_short_value_intact_but_trimmed()
    {
        Assert.Equal("課程大綱", CoursePdfComposer.Truncate("  課程大綱  "));
    }

    [Fact]
    public void Truncate_caps_a_long_value_with_an_ellipsis()
    {
        var input = string.Concat(Enumerable.Repeat(CjkParagraph(), 30)); // ~1200 chars, over the cap

        var result = CoursePdfComposer.Truncate(input)!;

        Assert.True(result.Length < input.Length);
        Assert.EndsWith("…", result);
    }

    // A paragraph of distinct Traditional-Chinese characters (~40 chars) for the CJK-embedding and
    // truncation checks.
    private static string CjkParagraph() =>
        "本課程涵蓋雲端運算基礎架構管理員的核心技能與實務操作包括身分存取儲存網路虛擬機器與監控。\n";
}
