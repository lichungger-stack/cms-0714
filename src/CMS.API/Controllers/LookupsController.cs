using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/lookups")]
public class LookupsController : ControllerBase
{
    private readonly ILookupRepository _repo;

    public LookupsController(ILookupRepository repo) => _repo = repo;

    /// <summary>Slim AppUser list for the AppRole user multiselect.</summary>
    [HttpGet("app-users")]
    public async Task<IActionResult> GetAppUsers(CancellationToken ct)
        => Ok(await _repo.GetAppUsersAsync(ct));
}
