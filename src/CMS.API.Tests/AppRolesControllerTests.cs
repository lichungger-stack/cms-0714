using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="AppRolesController"/> covering the AppRole endpoints
/// (list / filter, view, add, edit) against a mocked repository.
/// </summary>
public class AppRolesControllerTests
{
    private readonly Mock<IAppRoleRepository> _repo = new(MockBehavior.Strict);
    private AppRolesController CreateController() => new(_repo.Object);

    private static AppRole SampleRole(string roleId = "Admin") => new()
    {
        Pkid = 1,
        RoleId = roleId,
        RoleName = "Administrator",
        PermissionLevel = 1,
        Description = "系統管理員",
        UserCount = 3,
        UserIds = ["helen", "Jenny_Tsao", "miles@uuu.com.tw"]
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_roles()
    {
        var data = new List<AppRole> { SampleRole("Admin"), SampleRole("User") };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var roles = Assert.IsAssignableFrom<IEnumerable<AppRole>>(ok.Value);
        Assert.Equal(2, roles.Count());
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new AppRoleQuery { Keyword = "admin", PermissionLevel = 1 };
        var data = new List<AppRole> { SampleRole("Admin") };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var roles = Assert.IsAssignableFrom<IEnumerable<AppRole>>(ok.Value);
        Assert.Single(roles);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_role_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync("Admin", It.IsAny<CancellationToken>())).ReturnsAsync(SampleRole());

        var result = await CreateController().GetById("Admin", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var role = Assert.IsType<AppRole>(ok.Value);
        Assert.Equal("Admin", role.RoleId);
        Assert.Equal(3, role.UserIds.Count);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync("Nope", It.IsAny<CancellationToken>())).ReturnsAsync((AppRole?)null);

        var result = await CreateController().GetById("Nope", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201()
    {
        var request = new AppRoleRequest
        {
            RoleId = "Editor",
            RoleName = "Editor",
            PermissionLevel = 50,
            Description = "編輯者",
            UserIds = ["helen"]
        };
        _repo.Setup(r => r.ExistsAsync("Editor", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(5);
        _repo.Setup(r => r.GetByIdAsync("Editor", It.IsAny<CancellationToken>())).ReturnsAsync(SampleRole("Editor"));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal("Editor", created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_409_when_roleid_exists()
    {
        var request = new AppRoleRequest { RoleId = "Admin", RoleName = "Administrator" };
        _repo.Setup(r => r.ExistsAsync("Admin", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<AppRoleRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_returns_400_when_roleid_blank()
    {
        var request = new AppRoleRequest { RoleId = "  ", RoleName = "x" };

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_role()
    {
        var request = new AppRoleRequest
        {
            RoleId = "Admin",
            RoleName = "Administrator (updated)",
            PermissionLevel = 1,
            Description = "系統管理員",
            UserIds = ["helen", "miles@uuu.com.tw"]
        };
        _repo.Setup(r => r.ExistsAsync("Admin", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync("Admin", It.IsAny<CancellationToken>())).ReturnsAsync(SampleRole());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<AppRole>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_role_missing()
    {
        var request = new AppRoleRequest { RoleId = "Ghost", RoleName = "x" };
        _repo.Setup(r => r.ExistsAsync("Ghost", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<AppRoleRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_returns_204_when_removed()
    {
        _repo.Setup(r => r.DeleteAsync("Admin", It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().Delete("Admin", CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_404_when_nothing_removed()
    {
        _repo.Setup(r => r.DeleteAsync("Ghost", It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().Delete("Ghost", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }
}
