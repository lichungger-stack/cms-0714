using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for the <see cref="LookupsController"/> endpoints the FeaturedPromoItem board
/// depends on: the TrainingCenter tab list and the Promotion2 PromoCode autocomplete search.
/// </summary>
public class LookupsControllerTests
{
    private readonly Mock<ILookupRepository> _repo = new(MockBehavior.Strict);
    private LookupsController CreateController() => new(_repo.Object);

    private static readonly List<TrainingCenterLookup> Centers =
    [
        new() { Pkid = 1, Name = "台北" },
        new() { Pkid = 2, Name = "新竹" },
        new() { Pkid = 5, Name = "線上研討會" },
    ];

    private static readonly List<PromoCodeLookup> PromoCodes =
    [
        new()
        {
            Pkid = 12,
            PromoCode = "20251204_SkillTrainAI",
            Topic = "成為能AI協作的程式設計師",
            Description = "轉職就業養成班，三大主流語言任你選",
        },
        new()
        {
            Pkid = 13,
            PromoCode = "20251215_n8n",
            Topic = "n8n自動化三部曲",
            Description = "從自動化新手到企業級AI架構師學習路徑",
        },
    ];

    // ---- TrainingCenter tabs ----

    [Fact]
    public async Task GetTrainingCenters_returns_the_tab_list()
    {
        _repo.Setup(r => r.GetTrainingCentersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Centers);

        var result = await CreateController().GetTrainingCenters(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var centers = Assert.IsAssignableFrom<IEnumerable<TrainingCenterLookup>>(ok.Value).ToList();
        Assert.Equal(3, centers.Count);
        // Tab label = Name, tab value = pkid (the board's contract with the spec).
        Assert.Equal("台北", centers[0].Name);
        Assert.Equal((short)1, centers[0].Pkid);
    }

    // ---- PromoCode autocomplete ----

    [Fact]
    public async Task GetPromoCodes_passes_the_search_term_to_the_repository()
    {
        _repo.Setup(r => r.GetPromoCodesAsync("2025", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PromoCodes);

        var result = await CreateController().GetPromoCodes("2025", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(2, Assert.IsAssignableFrom<IEnumerable<PromoCodeLookup>>(ok.Value).Count());
        _repo.Verify(r => r.GetPromoCodesAsync("2025", 20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPromoCodes_returns_the_pkid_the_form_stores_as_Promotion_pkid()
    {
        _repo.Setup(r => r.GetPromoCodesAsync("SkillTrain", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PromoCodes.Take(1).ToList());

        var result = await CreateController().GetPromoCodes("SkillTrain", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var match = Assert.Single(Assert.IsAssignableFrom<IEnumerable<PromoCodeLookup>>(ok.Value));
        Assert.Equal(12, match.Pkid);
        Assert.Equal("20251204_SkillTrainAI", match.PromoCode);
    }

    [Fact]
    public async Task GetPromoCodes_carries_topic_and_description_for_the_blank_field_prefill()
    {
        _repo.Setup(r => r.GetPromoCodesAsync("n8n", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PromoCodes.Skip(1).ToList());

        var result = await CreateController().GetPromoCodes("n8n", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var match = Assert.Single(Assert.IsAssignableFrom<IEnumerable<PromoCodeLookup>>(ok.Value));
        Assert.Equal("n8n自動化三部曲", match.Topic);
        Assert.Equal("從自動化新手到企業級AI架構師學習路徑", match.Description);
    }

    [Fact]
    public async Task GetPromoCodes_accepts_a_null_term()
    {
        // The autocomplete fires with no term when the field is focused empty.
        _repo.Setup(r => r.GetPromoCodesAsync(null, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PromoCodes);

        var result = await CreateController().GetPromoCodes(null, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(2, Assert.IsAssignableFrom<IEnumerable<PromoCodeLookup>>(ok.Value).Count());
    }

    [Fact]
    public async Task GetPromoCodes_returns_empty_when_nothing_matches()
    {
        _repo.Setup(r => r.GetPromoCodesAsync("zzz", 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PromoCodeLookup>());

        var result = await CreateController().GetPromoCodes("zzz", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<PromoCodeLookup>>(ok.Value));
    }

    // The TOP (@take) cap and the LIKE pattern live in the repository SQL, which has no
    // automated coverage here — smoke-test them against the live DB.
}
