using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/course-groups")]
public class CourseGroupsController : ControllerBase
{
    private readonly ICourseGroupRepository _repo;

    public CourseGroupsController(ICourseGroupRepository repo) => _repo = repo;

    /// <summary>All course groups (default list, ordered by pkid).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CourseGroup>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<CourseGroup>>> Query(
        [FromBody] CourseGroupQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single course group by pkid (smallint IDENTITY PK).</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<CourseGroup>> GetById(short id, CancellationToken ct)
    {
        var courseGroup = await _repo.GetByIdAsync(id, ct);
        return courseGroup is null ? NotFound() : Ok(courseGroup);
    }

    /// <summary>Create a course group. 400 if a required field is missing. pkid is server-assigned.</summary>
    [HttpPost]
    public async Task<ActionResult<CourseGroup>> Create([FromBody] CourseGroupRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        var pkid = await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(pkid, ct);
        return CreatedAtAction(nameof(GetById), new { id = pkid }, created);
    }

    /// <summary>Update a course group (keyed by pkid in the body — pkid is immutable).</summary>
    [HttpPut]
    public async Task<ActionResult<CourseGroup>> Update([FromBody] CourseGroupRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        if (!await _repo.ExistsAsync(request.Pkid, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.Pkid, ct));
    }

    /// <summary>Delete a course group. 409 if it is still referenced by a PartnerCourseGroup (FK constraint).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(short id, CancellationToken ct)
    {
        try
        {
            var rows = await _repo.DeleteAsync(id, ct);
            return rows == 0 ? NotFound() : NoContent();
        }
        catch (SqlException ex) when (ex.Number == 547) // FK constraint violation.
        {
            return Conflict($"CourseGroup pkid '{id}' is still referenced and cannot be deleted.");
        }
    }

    // Required-field validation shared by Create/Update.
    private BadRequestObjectResult? Validate(CourseGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("群組說明 (Description) is required.");
        return null;
    }
}
