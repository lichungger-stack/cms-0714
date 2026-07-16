using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/publishstatuses")]
public class PublishStatusesController : ControllerBase
{
    private readonly IPublishStatusRepository _repo;

    public PublishStatusesController(IPublishStatusRepository repo) => _repo = repo;

    /// <summary>All statuses (default list).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PublishStatus>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<PublishStatus>>> Query(
        [FromBody] PublishStatusQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single status by pkid (user-supplied tinyint PK).</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<PublishStatus>> GetById(byte id, CancellationToken ct)
    {
        var status = await _repo.GetByIdAsync(id, ct);
        return status is null ? NotFound() : Ok(status);
    }

    /// <summary>Create a status. 400 if pkid/Description missing; 409 if the pkid already exists.</summary>
    [HttpPost]
    public async Task<ActionResult<PublishStatus>> Create([FromBody] PublishStatusRequest request, CancellationToken ct)
    {
        if (request.Pkid == 0)
            return BadRequest("主代碼 (pkid) is required and must be greater than 0.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("Description is required.");

        if (await _repo.ExistsAsync(request.Pkid, ct))
            return Conflict($"PublishStatus pkid '{request.Pkid}' already exists.");

        await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(request.Pkid, ct);
        return CreatedAtAction(nameof(GetById), new { id = request.Pkid }, created);
    }

    /// <summary>Update a status (keyed by pkid in the body — pkid is immutable).</summary>
    [HttpPut]
    public async Task<ActionResult<PublishStatus>> Update([FromBody] PublishStatusRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("Description is required.");

        if (!await _repo.ExistsAsync(request.Pkid, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.Pkid, ct));
    }

    /// <summary>Delete a status. 409 if it is still referenced by a Course/Promotion (FK constraint).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(byte id, CancellationToken ct)
    {
        try
        {
            var rows = await _repo.DeleteAsync(id, ct);
            return rows == 0 ? NotFound() : NoContent();
        }
        catch (SqlException ex) when (ex.Number == 547) // FK constraint violation.
        {
            return Conflict($"PublishStatus pkid '{id}' is still referenced and cannot be deleted.");
        }
    }
}
