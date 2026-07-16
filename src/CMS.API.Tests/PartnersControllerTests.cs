using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="PartnersController"/> covering the Partner endpoints
/// (list / filter, view, add, edit, delete) against a mocked repository.
/// </summary>
public class PartnersControllerTests
{
    private readonly Mock<IPartnerRepository> _repo = new(MockBehavior.Strict);
    private PartnersController CreateController() => new(_repo.Object);

    private static Partner SamplePartner(short pkid = 1) => new()
    {
        Pkid = pkid,
        Name = "微軟",
        AppKey = "MS",
        NameOnPartnerMenu = "微軟認證課程",
        NameOnCourseDetailPage = "微軟",
        DisplayOrder = 1,
        ImageFilename = "ms.png"
    };

    private static PartnerRequest SampleRequest(short pkid = 0) => new()
    {
        Pkid = pkid,
        Name = "微軟",
        AppKey = "MS",
        NameOnPartnerMenu = "微軟認證課程",
        NameOnCourseDetailPage = "微軟",
        DisplayOrder = 1,
        ImageFilename = "ms.png"
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_partners()
    {
        var data = new List<Partner> { SamplePartner(1), SamplePartner(2) };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var partners = Assert.IsAssignableFrom<IEnumerable<Partner>>(ok.Value);
        Assert.Equal(2, partners.Count());
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new PartnerQuery { Keyword = "微軟" };
        var data = new List<Partner> { SamplePartner(1) };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var partners = Assert.IsAssignableFrom<IEnumerable<Partner>>(ok.Value);
        Assert.Single(partners);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_partner_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(SamplePartner());

        var result = await CreateController().GetById(1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var partner = Assert.IsType<Partner>(ok.Value);
        Assert.Equal((short)1, partner.Pkid);
        Assert.Equal("微軟", partner.Name);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync((short)99, It.IsAny<CancellationToken>())).ReturnsAsync((Partner?)null);

        var result = await CreateController().GetById(99, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201_with_new_pkid()
    {
        var request = SampleRequest();
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync((short)7);
        _repo.Setup(r => r.GetByIdAsync((short)7, It.IsAny<CancellationToken>())).ReturnsAsync(SamplePartner(7));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal((short)7, created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_400_when_name_blank()
    {
        var request = SampleRequest();
        request.Name = "  ";

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_returns_400_when_appkey_blank()
    {
        var request = SampleRequest();
        request.AppKey = "";

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_partner()
    {
        var request = SampleRequest(1);
        request.Name = "微軟（更新）";
        _repo.Setup(r => r.ExistsAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync((short)1, It.IsAny<CancellationToken>())).ReturnsAsync(SamplePartner());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<Partner>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_partner_missing()
    {
        var request = SampleRequest(99);
        _repo.Setup(r => r.ExistsAsync((short)99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<PartnerRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_returns_400_when_name_blank()
    {
        var request = SampleRequest(1);
        request.Name = "";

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
