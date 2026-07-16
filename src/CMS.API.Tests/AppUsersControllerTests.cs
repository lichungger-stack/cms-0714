using CMS.API.Controllers;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace CMS.API.Tests;

/// <summary>
/// Unit tests for <see cref="AppUsersController"/> covering the AppUser endpoints
/// (list / filter, view, add, edit, delete, reset-password) against a mocked repository.
/// PasswordHash is server-managed and never appears on the DTOs, so it is not asserted here.
/// </summary>
public class AppUsersControllerTests
{
    private readonly Mock<IAppUserRepository> _repo = new(MockBehavior.Strict);
    private AppUsersController CreateController() => new(_repo.Object);

    private static AppUser SampleUser(string userId = "helen") => new()
    {
        Pkid = 1,
        UserId = userId,
        UserName = "Helen Wang",
        IsActive = true,
        PasswordUpdatedTime = new DateTime(2026, 6, 4, 12, 49, 14),
        RoleCount = 2,
        RoleIds = ["Admin", "Editor"]
    };

    // ---- LIST ----

    [Fact]
    public async Task GetAll_returns_all_users()
    {
        var data = new List<AppUser> { SampleUser("helen"), SampleUser("miles") };
        _repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var users = Assert.IsAssignableFrom<IEnumerable<AppUser>>(ok.Value);
        Assert.Equal(2, users.Count());
    }

    // ---- FILTER ----

    [Fact]
    public async Task Query_passes_filter_and_returns_matches()
    {
        var query = new AppUserQuery { Keyword = "hel", IsActive = true };
        var data = new List<AppUser> { SampleUser("helen") };
        _repo.Setup(r => r.QueryAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(data);

        var result = await CreateController().Query(query, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var users = Assert.IsAssignableFrom<IEnumerable<AppUser>>(ok.Value);
        Assert.Single(users);
        _repo.Verify(r => r.QueryAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- VIEW ----

    [Fact]
    public async Task GetById_returns_user_when_found()
    {
        _repo.Setup(r => r.GetByIdAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser());

        var result = await CreateController().GetById("helen", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var user = Assert.IsType<AppUser>(ok.Value);
        Assert.Equal("helen", user.UserId);
        Assert.Equal(2, user.RoleIds.Count);
    }

    [Fact]
    public async Task GetById_returns_404_when_missing()
    {
        _repo.Setup(r => r.GetByIdAsync("nope", It.IsAny<CancellationToken>())).ReturnsAsync((AppUser?)null);

        var result = await CreateController().GetById("nope", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---- ADD ----

    [Fact]
    public async Task Create_inserts_and_returns_201()
    {
        var request = new AppUserRequest
        {
            UserId = "newbie",
            UserName = "New Bie",
            IsActive = true,
            RoleIds = ["Admin"]
        };
        _repo.Setup(r => r.ExistsAsync("newbie", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(5);
        _repo.Setup(r => r.GetByIdAsync("newbie", It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser("newbie"));

        var result = await CreateController().Create(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal("newbie", created.RouteValues!["id"]);
        _repo.Verify(r => r.CreateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_returns_409_when_userid_exists()
    {
        var request = new AppUserRequest { UserId = "helen", UserName = "Helen Wang" };
        _repo.Setup(r => r.ExistsAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        _repo.Verify(r => r.CreateAsync(It.IsAny<AppUserRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_returns_400_when_userid_blank()
    {
        var request = new AppUserRequest { UserId = "  ", UserName = "x" };

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_returns_400_when_username_blank()
    {
        var request = new AppUserRequest { UserId = "newbie", UserName = "  " };

        var result = await CreateController().Create(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- EDIT ----

    [Fact]
    public async Task Update_saves_and_returns_updated_user()
    {
        var request = new AppUserRequest
        {
            UserId = "helen",
            UserName = "Helen Wang (updated)",
            IsActive = false,
            RoleIds = ["Admin"]
        };
        _repo.Setup(r => r.ExistsAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repo.Setup(r => r.UpdateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _repo.Setup(r => r.GetByIdAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser());

        var result = await CreateController().Update(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<AppUser>(ok.Value);
        _repo.Verify(r => r.UpdateAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_returns_404_when_user_missing()
    {
        var request = new AppUserRequest { UserId = "ghost", UserName = "x" };
        _repo.Setup(r => r.ExistsAsync("ghost", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateController().Update(request, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
        _repo.Verify(r => r.UpdateAsync(It.IsAny<AppUserRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_returns_204_when_removed()
    {
        _repo.Setup(r => r.DeleteAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().Delete("helen", CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_returns_404_when_nothing_removed()
    {
        _repo.Setup(r => r.DeleteAsync("ghost", It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().Delete("ghost", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    // ---- RESET PASSWORD ----

    [Fact]
    public async Task ResetPassword_returns_204_when_user_exists()
    {
        _repo.Setup(r => r.ResetPasswordAsync("helen", It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateController().ResetPassword("helen", CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        _repo.Verify(r => r.ResetPasswordAsync("helen", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResetPassword_returns_404_when_user_missing()
    {
        _repo.Setup(r => r.ResetPasswordAsync("ghost", It.IsAny<CancellationToken>())).ReturnsAsync(0);

        var result = await CreateController().ResetPassword("ghost", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }
}
