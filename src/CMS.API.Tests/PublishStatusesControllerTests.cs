using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="PublishStatusesController"/> covering the PublishStatus endpoints
/// (list / filter, view, add, edit, delete) against a mocked repository.
/// </summary>
public class PublishStatusesControllerTests
{
    private readonly Mock<IPublishStatusRepository> _repo = new(MockBehavior.Strict);
    private PublishStatusesController CreateController() => new(_repo.Object);

    private static PublishStatus SampleStatus(byte pkid = 1) => new()
    {
        Pkid = pkid,
        Description = "草稿",
        IsDraft = true,
        IsPublished = false,
        IsDiscontinued = false
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_statuses()
    {
        var data = new List<PublishStatus> { SampleStatus(1), SampleStatus(2) };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var statuses = Assert.IsAssignableFrom<IEnumerable<PublishStatus>>(ok.Value);
        Assert.Equal(2, statuses.Count());
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new PublishStatusQuery { Keyword = "發布", IsPublished = true };
        var data = new List<PublishStatus> { SampleStatus(2) };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var statuses = Assert.IsAssignableFrom<IEnumerable<PublishStatus>>(ok.Value);
        Assert.Single(statuses);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_status_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync((byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleStatus());

        var result = await CreateController().GetById(1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var status = Assert.IsType<PublishStatus>(ok.Value);
        Assert.Equal((byte)1, status.Pkid);
        Assert.True(status.IsDraft);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync((byte)99, It.IsAny<CancellationToken>())).ReturnsAsync((PublishStatus?)null);

        var result = await CreateController().GetById(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201()
    {
        var request = new PublishStatusRequest
        {
            Pkid = 5,
            Description = "已停用",
            IsDraft = false,
            IsPublished = false,
            IsDiscontinued = true
        };
        _repo.Setup(r => r.ExistsAsync((byte)5, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync((byte)5, It.IsAny<CancellationToken>())).ReturnsAsync(SampleStatus(5));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal((byte)5, created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_409_when_pkid_exists()
    {
        var request = new PublishStatusRequest { Pkid = 1, Description = "草稿" };
        _repo.Setup(r => r.ExistsAsync((byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<PublishStatusRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_returns_400_when_pkid_zero()
    {
        var request = new PublishStatusRequest { Pkid = 0, Description = "草稿" };

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_returns_400_when_description_blank()
    {
        var request = new PublishStatusRequest { Pkid = 3, Description = "  " };

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_status()
    {
        var request = new PublishStatusRequest
        {
            Pkid = 1,
            Description = "草稿（更新）",
            IsDraft = true,
            IsPublished = false,
            IsDiscontinued = false
        };
        _repo.Setup(r => r.ExistsAsync((byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync((byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleStatus());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<PublishStatus>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_status_missing()
    {
        var request = new PublishStatusRequest { Pkid = 99, Description = "x" };
        _repo.Setup(r => r.ExistsAsync((byte)99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<PublishStatusRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_400_when_description_blank()
    {
        var request = new PublishStatusRequest { Pkid = 1, Description = "" };

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_returns_204_when_removed()
    {
        _repo.Setup(r => r.DeleteAsync((byte)1, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().Delete(1, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_404_when_nothing_removed()
    {
        _repo.Setup(r => r.DeleteAsync((byte)99, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().Delete(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }
}
