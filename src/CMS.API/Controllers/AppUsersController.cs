using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/appusers")]
public class AppUsersController : ControllerBase
{
    private readonly IAppUserRepository _repo;

    public AppUsersController(IAppUserRepository repo) => _repo = repo;

    /// <summary>All users (default list).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppUser>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<AppUser>>> Query([FromBody] AppUserQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single user by UserId (string PK), including assigned role ids.</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AppUser>> GetById(string id, CancellationToken ct)
    {
        var user = await _repo.GetByIdAsync(id, ct);
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>Create a user. 409 if the UserId already exists. Server sets the password.</summary>
    [HttpPost]
    public async Task<ActionResult<AppUser>> Create([FromBody] AppUserRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return BadRequest("UserId is required.");
        if (string.IsNullOrWhiteSpace(request.UserName))
            return BadRequest("UserName is required.");

        if (await _repo.ExistsAsync(request.UserId, ct))
            return Conflict($"UserId '{request.UserId}' already exists.");

        await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(request.UserId, ct);
        return CreatedAtAction(nameof(GetById), new { id = request.UserId }, created);
    }

    /// <summary>Update a user (keyed by UserId in the body — UserId is immutable). PasswordHash untouched.</summary>
    [HttpPut]
    public async Task<ActionResult<AppUser>> Update([FromBody] AppUserRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.UserId))
            return BadRequest("UserId is required.");
        if (string.IsNullOrWhiteSpace(request.UserName))
            return BadRequest("UserName is required.");

        if (!await _repo.ExistsAsync(request.UserId, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.UserId, ct));
    }

    /// <summary>Delete a user and its role assignments.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var rows = await _repo.DeleteAsync(id, ct);
        return rows == 0 ? NotFound() : NoContent();
    }

    /// <summary>
    /// Reset the user's password to the system default. Admin only. 404 if the user does not exist.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Admin is enforced here, not merely hidden in the UI.</b> This is the first real
    /// server-side role boundary in the API — everything else settles for the fallback policy's
    /// "any authenticated user". Angular hides the button from non-Admins, but that is menu
    /// cosmetics: the route stays reachable and a signed-in non-Admin can POST here directly, so
    /// the attribute is what actually stops them. A non-Admin gets 403 (authenticated, not
    /// permitted) rather than 401 — which also keeps Angular's <c>unauthorizedInterceptor</c> out
    /// of it, since a 401 would clear the session and bounce a merely-underprivileged user to
    /// /login.
    /// </para>
    /// <para>
    /// This works only because <c>Program.cs</c> sets <c>RoleClaimType</c> to the verbatim
    /// <c>role</c> claim and <c>MapInboundClaims = false</c>: <c>JwtTokenFactory</c> writes
    /// <c>role</c> rather than the .NET <c>ClaimTypes.Role</c> URI, so the default inbound mapping
    /// would silently make this attribute match nothing and 403 every caller, Admin included.
    /// </para>
    /// <para>
    /// The target user comes from the route and the response body is empty — no password or hash
    /// crosses the wire in either direction. The default password itself is read from SysConfig at
    /// reset time inside <c>AppUserRepository.ResetPasswordAsync</c>.
    /// </para>
    /// </remarks>
    [HttpPost("{id}/reset-password")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(string id, CancellationToken ct)
    {
        var rows = await _repo.ResetPasswordAsync(id, ct);
        return rows == 0 ? NotFound() : NoContent();
    }
}
