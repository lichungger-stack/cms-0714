using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="CoursesController"/> covering the Course endpoints
/// (list / filter, view, add, edit, delete) against a mocked repository.
/// </summary>
public class CoursesControllerTests
{
    private readonly Mock<ICourseRepository> _repo = new(MockBehavior.Strict);
    private CoursesController CreateController() => new(_repo.Object);

    private static readonly DateOnly On = new(2026, 1, 1);
    private static readonly DateOnly Off = new(2036, 1, 1);

    private static Course SampleCourse(int pkid = 1) => new()
    {
        Pkid = pkid,
        Title = "Azure 系統管理",
        CourseId = "AZ-104",
        ProdCourseId = "P-AZ-104",
        FriendlyUrl = "az-104",
        DisplayOrder = 10,
        PartnerPkid = 1,
        PartnerName = "Microsoft",
        CourseGroupPkid = 2,
        CourseGroupDescription = "微軟認證",
        PublishStatusPkid = 1,
        PublishStatusDescription = "已上架",
        ScheduleOn = On,
        ScheduleOff = Off,
        Hour = 35,
        ListPrice = 24000m,
        LearningCredit = 3.5m,
        CanRepeat = true,
        CertificationPkids = [5, 6],
        JobCategoryPkids = [3],
    };

    private static CourseRequest SampleRequest(int pkid = 0) => new()
    {
        Pkid = pkid,
        Title = "Azure 系統管理",
        CourseId = "AZ-104",
        ProdCourseId = "P-AZ-104",
        FriendlyUrl = "az-104",
        DisplayOrder = 10,
        PartnerPkid = 1,
        CourseGroupPkid = 2,
        PublishStatusPkid = 1,
        ScheduleOn = On,
        ScheduleOff = Off,
        Hour = 35,
        ListPrice = 24000m,
        LearningCredit = 3.5m,
        CanRepeat = true,
        CertificationPkids = [5, 6],
        JobCategoryPkids = [3],
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_courses()
    {
        var data = new List<Course> { SampleCourse(1), SampleCourse(2) };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var courses = Assert.IsAssignableFrom<IEnumerable<Course>>(ok.Value);
        Assert.Equal(2, courses.Count());
    }

    [Fact]
    public async Task GetAll_returns_the_joined_fk_labels()
    {
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Course> { SampleCourse() });

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var course = Assert.IsAssignableFrom<IEnumerable<Course>>(ok.Value).Single();
        Assert.Equal("Microsoft", course.PartnerName);
        Assert.Equal("微軟認證", course.CourseGroupDescription);
        Assert.Equal("已上架", course.PublishStatusDescription);
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new CourseQuery { Keyword = "Azure" };
        var data = new List<Course> { SampleCourse(1) };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var courses = Assert.IsAssignableFrom<IEnumerable<Course>>(ok.Value);
        Assert.Single(courses);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Query_passes_every_filter_field_through_untouched()
    {
        var query = new CourseQuery
        {
            Keyword = "Azure",
            PartnerPkid = 1,
            CourseGroupPkid = 2,
            PublishStatusPkid = 1,
            ScheduleOnFrom = On,
            ScheduleOnTo = Off,
            ScheduleOffFrom = On,
            ScheduleOffTo = Off,
            CanRepeat = true,
        };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Course>());

        await CreateController().Query(query, CancellationToken.None);

        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_course_with_nn_lists_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourse());

        var result = await CreateController().GetById(1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var course = Assert.IsType<Course>(ok.Value);
        Assert.Equal(1, course.Pkid);
        Assert.Equal("AZ-104", course.CourseId);
        Assert.Equal([5, 6], course.CertificationPkids);
        Assert.Equal([(short)3], course.JobCategoryPkids);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((Course?)null);

        var result = await CreateController().GetById(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201_with_new_pkid()
    {
        var request = SampleRequest();
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(7);
        _repo.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourse(7));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(7, created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Title")]
    [InlineData("CourseId")]
    [InlineData("ProdCourseId")]
    [InlineData("FriendlyUrl")]
    public async Task Create_returns_400_when_a_required_string_is_blank(string field)
    {
        var request = SampleRequest();
        switch (field)
        {
            case "Title": request.Title = "  "; break;
            case "CourseId": request.CourseId = ""; break;
            case "ProdCourseId": request.ProdCourseId = "  "; break;
            case "FriendlyUrl": request.FriendlyUrl = ""; break;
        }

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<CourseRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_returns_400_when_schedule_off_precedes_schedule_on()
    {
        var request = SampleRequest();
        request.ScheduleOn = new DateOnly(2026, 6, 1);
        request.ScheduleOff = new DateOnly(2026, 5, 1);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<CourseRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_accepts_a_null_course_group_and_empty_nn_lists()
    {
        var request = SampleRequest();
        request.CourseGroupPkid = null;   // nullable FK
        request.CertificationPkids = [];
        request.JobCategoryPkids = [];
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(8);
        _repo.Setup(r => r.GetByIdAsync(8, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourse(8));

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_course()
    {
        var request = SampleRequest(1);
        request.Title = "Azure 系統管理（更新）";
        _repo.Setup(r => r.ExistsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(SampleCourse());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<Course>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_course_missing()
    {
        var request = SampleRequest(99);
        _repo.Setup(r => r.ExistsAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<CourseRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_400_when_title_blank()
    {
        var request = SampleRequest(1);
        request.Title = "";

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _repo.Verify(r => r.ExistsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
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

    // The 409-on-FK-547 path is not unit-testable: SqlException has no public constructor, so
    // the mocked repository cannot throw a realistic one. Same gap as the sibling
    // Partner/CourseGroup suites — that branch needs a live-DB integration check.
}
