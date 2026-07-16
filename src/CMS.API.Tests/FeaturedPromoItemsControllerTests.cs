using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="FeaturedPromoItemsController"/> covering the board endpoints
/// (list / week+centre filter, view, add, edit, slot move, delete) against a mocked repository.
/// </summary>
public class FeaturedPromoItemsControllerTests
{
    private readonly Mock<IFeaturedPromoItemRepository> _repo = new(MockBehavior.Strict);
    private FeaturedPromoItemsController CreateController() => new(_repo.Object);

    // 2026-03-16 is a Monday; the board week it anchors runs to Sunday 2026-03-22.
    private static readonly DateOnly Monday = new(2026, 3, 16);
    private static readonly DateOnly Wednesday = new(2026, 3, 18);
    private static readonly DateOnly Sunday = new(2026, 3, 22);

    private static FeaturedPromoItem SampleItem(int pkid = 1, byte slot = 1) => new()
    {
        Pkid = pkid,
        ScheduleOn = Monday,
        TrainingCenterPkid = 1,
        TrainingCenterName = "台北",
        Slot = slot,
        PromotionPkid = 12,
        PromoCode = "20251204_SkillTrainAI",
        Topic = "成為能AI協作的程式設計師",
        Description = "轉職就業養成班，三大主流語言任你選",
    };

    private static FeaturedPromoItemRequest SampleRequest(int pkid = 0, byte slot = 1) => new()
    {
        Pkid = pkid,
        ScheduleOn = Monday,
        TrainingCenterPkid = 1,
        Slot = slot,
        PromotionPkid = 12,
        Topic = "成為能AI協作的程式設計師",
        Description = "轉職就業養成班，三大主流語言任你選",
    };

    /// <summary>The happy-path slot check — nothing occupies the target cell.</summary>
    private void SetupSlotFree(int? excludePkid = null)
        => _repo.Setup(r => r.SlotTakenAsync(
                It.IsAny<DateOnly>(), It.IsAny<short>(), It.IsAny<byte>(), excludePkid,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_items()
    {
        var data = new List<FeaturedPromoItem> { SampleItem(1, 1), SampleItem(2, 2) };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(2, Assert.IsAssignableFrom<IEnumerable<FeaturedPromoItem>>(ok.Value).Count());
    }

    [Fact]
    public async Task GetAll_returns_the_joined_fk_labels()
    {
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<FeaturedPromoItem> { SampleItem() });

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var item = Assert.IsAssignableFrom<IEnumerable<FeaturedPromoItem>>(ok.Value).Single();
        Assert.Equal("台北", item.TrainingCenterName);
        Assert.Equal("20251204_SkillTrainAI", item.PromoCode);
    }

    // ---- FILTER: the one-week ScheduleOn window ----

    [Fact]
    public async Task Query_snaps_a_midweek_WeekStart_back_to_that_weeks_monday()
    {
        FeaturedPromoItemQuery? captured = null;
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FeaturedPromoItemQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new List<FeaturedPromoItem>());

        await CreateController().Query(new FeaturedPromoItemQuery { WeekStart = Wednesday }, CancellationToken.None);

        Assert.Equal(Monday, captured!.WeekStart);
    }

    [Fact]
    public async Task Query_leaves_a_monday_WeekStart_alone()
    {
        FeaturedPromoItemQuery? captured = null;
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FeaturedPromoItemQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new List<FeaturedPromoItem>());

        await CreateController().Query(new FeaturedPromoItemQuery { WeekStart = Monday }, CancellationToken.None);

        Assert.Equal(Monday, captured!.WeekStart);
    }

    [Fact]
    public async Task Query_snaps_sunday_back_to_the_monday_that_starts_its_week()
    {
        // The Sunday trap: DayOfWeek counts Sunday = 0, so a naive snap would jump forward a week
        // and the board would show the wrong seven days.
        FeaturedPromoItemQuery? captured = null;
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FeaturedPromoItemQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new List<FeaturedPromoItem>());

        await CreateController().Query(new FeaturedPromoItemQuery { WeekStart = Sunday }, CancellationToken.None);

        Assert.Equal(Monday, captured!.WeekStart);
    }

    [Fact]
    public async Task Query_leaves_a_null_WeekStart_null()
    {
        FeaturedPromoItemQuery? captured = null;
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FeaturedPromoItemQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new List<FeaturedPromoItem>());

        await CreateController().Query(new FeaturedPromoItemQuery { TrainingCenterPkid = 1 }, CancellationToken.None);

        Assert.Null(captured!.WeekStart);
    }

    // ---- FILTER: the TrainingCenter tab ----

    [Fact]
    public async Task Query_passes_the_training_center_filter_through_untouched()
    {
        FeaturedPromoItemQuery? captured = null;
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FeaturedPromoItemQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new List<FeaturedPromoItem> { SampleItem() });

        var result = await CreateController().Query(
            new FeaturedPromoItemQuery { TrainingCenterPkid = 3, WeekStart = Wednesday }, CancellationToken.None);

        Assert.Equal((short)3, captured!.TrainingCenterPkid);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Single(Assert.IsAssignableFrom<IEnumerable<FeaturedPromoItem>>(ok.Value));
    }

    [Fact]
    public async Task Query_returns_only_the_rows_the_repository_matched()
    {
        var taipeiOnly = new List<FeaturedPromoItem> { SampleItem(1, 1), SampleItem(2, 2) };
        _repo.Setup(r => r.QueryAsync(It.IsAny<FeaturedPromoItemQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(taipeiOnly);

        var result = await CreateController().Query(
            new FeaturedPromoItemQuery { TrainingCenterPkid = 1, WeekStart = Monday }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var items = Assert.IsAssignableFrom<IEnumerable<FeaturedPromoItem>>(ok.Value);
        Assert.All(items, i => Assert.Equal((short)1, i.TrainingCenterPkid));
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_item_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem());

        var result = await CreateController().GetById(1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var item = Assert.IsType<FeaturedPromoItem>(ok.Value);
        Assert.Equal(1, item.Pkid);
        Assert.Equal("20251204_SkillTrainAI", item.PromoCode);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FeaturedPromoItem?)null);

        var result = await CreateController().GetById(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201_with_new_pkid()
    {
        var request = SampleRequest();
        SetupSlotFree();
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(7);
        _repo.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(7));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(7, created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_409_when_the_date_center_slot_cell_is_taken()
    {
        // IX_FeaturedPromoItem_UniqueDateLocSlot — checked up-front so the caller gets a 409
        // instead of a SQL 2627 surfacing as a 500.
        var request = SampleRequest();
        _repo.Setup(r => r.SlotTakenAsync(Monday, (short)1, (byte)1, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)4)]
    public async Task Create_returns_400_when_slot_is_outside_1_to_3(byte slot)
    {
        var request = SampleRequest(slot: slot);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Topic")]
    [InlineData("Description")]
    public async Task Create_returns_400_when_a_required_string_is_blank(string field)
    {
        var request = SampleRequest();
        switch (field)
        {
            case "Topic": request.Topic = "  "; break;
            case "Description": request.Description = ""; break;
        }

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_returns_400_when_no_promotion_was_resolved()
    {
        // The form only sets PromotionPkid once a PromoCode suggestion is picked; 0 means the
        // user typed a code that never resolved.
        var request = SampleRequest();
        request.PromotionPkid = 0;

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_accepts_slot_3_the_upper_bound()
    {
        var request = SampleRequest(slot: 3);
        SetupSlotFree();
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(9);
        _repo.Setup(r => r.GetByIdAsync(9, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(9, 3));

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_item()
    {
        var request = SampleRequest(1);
        request.Topic = "成為能AI協作的程式設計師（更新）";
        _repo.Setup(r => r.ExistsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        SetupSlotFree(1);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<FeaturedPromoItem>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_excludes_the_edited_row_from_its_own_slot_check()
    {
        // Re-saving a row without moving it must not conflict with itself.
        var request = SampleRequest(1);
        _repo.Setup(r => r.ExistsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.SlotTakenAsync(Monday, (short)1, (byte)1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem());

        await CreateController().Update(request, CancellationToken.None);

        _repo.Verify(
            r => r.SlotTakenAsync(Monday, (short)1, (byte)1, 1, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Update_returns_409_when_another_row_holds_the_target_cell()
    {
        var request = SampleRequest(1, slot: 2);
        _repo.Setup(r => r.ExistsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.SlotTakenAsync(Monday, (short)1, (byte)2, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_404_when_item_missing()
    {
        var request = SampleRequest(99);
        _repo.Setup(r => r.ExistsAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<FeaturedPromoItemRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_400_when_topic_blank()
    {
        var request = SampleRequest(1);
        request.Topic = "";

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.ExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- SLOT MOVE (the + / -- board actions) ----

    [Fact]
    public async Task MoveDown_moves_the_item_to_the_next_slot()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(1, 1));
        _repo.Setup(r => r.MoveToSlotAsync(1, (byte)2, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var result = await CreateController().MoveDown(1, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(r => r.MoveToSlotAsync(1, (byte)2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MoveUp_moves_the_item_to_the_previous_slot()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(1, 2));
        _repo.Setup(r => r.MoveToSlotAsync(1, (byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(3);

        var result = await CreateController().MoveUp(1, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(r => r.MoveToSlotAsync(1, (byte)1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MoveDown_returns_400_at_the_bottom_slot()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(1, 3));

        var result = await CreateController().MoveDown(1, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        _repo.Verify(r => r.MoveToSlotAsync(It.IsAny<int>(), It.IsAny<byte>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MoveUp_returns_400_at_the_top_slot()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleItem(1, 1));

        var result = await CreateController().MoveUp(1, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        _repo.Verify(r => r.MoveToSlotAsync(It.IsAny<int>(), It.IsAny<byte>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MoveDown_returns_404_when_item_missing()
    {
        _repo.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync((FeaturedPromoItem?)null);

        var result = await CreateController().MoveDown(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_returns_204_when_removed()
    {
        _repo.Setup(r => r.DeleteAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().Delete(1, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_404_when_nothing_removed()
    {
        _repo.Setup(r => r.DeleteAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().Delete(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // No FK-547 409 test here, and no gap either: nothing in the schema references
    // FeaturedPromoItem, so unlike Course/Partner/CourseGroup its DELETE has no conflict branch.
    // The swap inside MoveToSlotAsync is repository SQL — it needs the live-DB smoke test.
}
