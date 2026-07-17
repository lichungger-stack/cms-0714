using CMS.API.Infrastructure;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Sets the QuestPDF Community license and registers the embedded Noto Sans TC font once for the
/// whole collection. Both are process-global QuestPDF statics: without the license a render throws,
/// and without the font the CJK proxy assertions can't hold. Run order across test classes is
/// otherwise undefined, so composer tests must not depend on a WebApplicationFactory having booted.
/// </summary>
public sealed class QuestPdfFixture
{
    public QuestPdfFixture() => PdfSetup.ConfigureQuestPdf();
}

[CollectionDefinition(QuestPdfCollection.Name)]
public sealed class QuestPdfCollection : ICollectionFixture<QuestPdfFixture>
{
    public const string Name = "QuestPDF";
}
