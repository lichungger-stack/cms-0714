using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="CourseGroupsController"/> covering the CourseGroup endpoints
/// (list / filter, view, add, edit, delete) against a mocked repository.
/// </summary>
public class CourseGroupsControllerTests
{
    private readonly Mock<ICourseGroupRepository> _repo = new(MockBehavior.Strict);
    private CourseGroupsController CreateController() => new(_repo.Object);

    private static CourseGroup SampleCourseGroup(short pkid = 1) => new()
    {
        Pkid = pkid,
        Description = "微軟認證",
    };

    private static CourseGroupRequest SampleRequest(short pkid = 0) => new()
    {
        Pkid = pkid,
        Description = "微軟認證",
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_course_groups()
    {
        var data = new List<CourseGroup> { SampleCourseGroup(1), SampleCourseGroup(2) };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var groups = Assert.IsAssignableFrom<IEnumerable<CourseGroup>>(ok.Value);
        Assert.Equal(2, groups.Count());
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new CourseGroupQuery { Keyword = "微軟" };
        var data = new List<CourseGroup> { SampleCourseGroup(1) };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var groups = Assert.IsAssignableFrom<IEnumerable<CourseGroup>>(ok.Value);
        Assert.Single(groups);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_course_group_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourseGroup());

        var result = await CreateController().GetById(1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var group = Assert.IsType<CourseGroup>(ok.Value);
        Assert.Equal((short)1, group.Pkid);
        Assert.Equal("微軟認證", group.Description);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync((short)99, It.IsAny<CancellationToken>())).ReturnsAsync((CourseGroup?)null);

        var result = await CreateController().GetById(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201_with_new_pkid()
    {
        var request = SampleRequest();
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync((short)7);
        _repo.Setup(r => r.GetByIdAsync((short)7, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourseGroup(7));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal((short)7, created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_400_when_description_blank()
    {
        var request = SampleRequest();
        request.Description = "  ";

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_course_group()
    {
        var request = SampleRequest(1);
        request.Description = "微軟認證（更新）";
        _repo.Setup(r => r.ExistsAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourseGroup());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<CourseGroup>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_course_group_missing()
    {
        var request = SampleRequest(99);
        _repo.Setup(r => r.ExistsAsync((short)99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<CourseGroupRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_400_when_description_blank()
    {
        var request = SampleRequest(1);
        request.Description = "";

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_returns_204_when_removed()
    {
        _repo.Setup(r => r.DeleteAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().Delete(1, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_404_when_nothing_removed()
    {
        _repo.Setup(r => r.DeleteAsync((short)99, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().Delete(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }
}
