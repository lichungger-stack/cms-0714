using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/approles")]
public class AppRolesController : ControllerBase
{
    private readonly IAppRoleRepository _repo;

    public AppRolesController(IAppRoleRepository repo) => _repo = repo;

    /// <summary>All roles (default list).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppRole>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<AppRole>>> Query([FromBody] AppRoleQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single role by RoleId (string PK), including assigned user ids.</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AppRole>> GetById(string id, CancellationToken ct)
    {
        var role = await _repo.GetByIdAsync(id, ct);
        return role is null ? NotFound() : Ok(role);
    }

    /// <summary>Create a role. 409 if the RoleId already exists.</summary>
    [HttpPost]
    public async Task<ActionResult<AppRole>> Create([FromBody] AppRoleRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RoleId))
            return BadRequest("RoleId is required.");

        if (await _repo.ExistsAsync(request.RoleId, ct))
            return Conflict($"RoleId '{request.RoleId}' already exists.");

        await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(request.RoleId, ct);
        return CreatedAtAction(nameof(GetById), new { id = request.RoleId }, created);
    }

    /// <summary>Update a role (keyed by RoleId in the body — RoleId is immutable).</summary>
    [HttpPut]
    public async Task<ActionResult<AppRole>> Update([FromBody] AppRoleRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RoleId))
            return BadRequest("RoleId is required.");

        if (!await _repo.ExistsAsync(request.RoleId, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.RoleId, ct));
    }

    /// <summary>Delete a role and its user assignments.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var rows = await _repo.DeleteAsync(id, ct);
        return rows == 0 ? NotFound() : NoContent();
    }
}
