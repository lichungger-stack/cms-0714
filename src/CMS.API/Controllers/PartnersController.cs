using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/partners")]
public class PartnersController : ControllerBase
{
    private readonly IPartnerRepository _repo;

    public PartnersController(IPartnerRepository repo) => _repo = repo;

    /// <summary>All partners (default list, ordered by DisplayOrder).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Partner>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<Partner>>> Query(
        [FromBody] PartnerQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single partner by pkid (smallint IDENTITY PK).</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<Partner>> GetById(short id, CancellationToken ct)
    {
        var partner = await _repo.GetByIdAsync(id, ct);
        return partner is null ? NotFound() : Ok(partner);
    }

    /// <summary>Create a partner. 400 if a required field is missing. pkid is server-assigned.</summary>
    [HttpPost]
    public async Task<ActionResult<Partner>> Create([FromBody] PartnerRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        var pkid = await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(pkid, ct);
        return CreatedAtAction(nameof(GetById), new { id = pkid }, created);
    }

    /// <summary>Update a partner (keyed by pkid in the body — pkid is immutable).</summary>
    [HttpPut]
    public async Task<ActionResult<Partner>> Update([FromBody] PartnerRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        if (!await _repo.ExistsAsync(request.Pkid, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.Pkid, ct));
    }

    /// <summary>Delete a partner. 409 if it is still referenced by a Course/Certification/PartnerCourseGroup (FK constraint).</summary>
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
            return Conflict($"Partner pkid '{id}' is still referenced and cannot be deleted.");
        }
    }

    // Required-field validation shared by Create/Update.
    private BadRequestObjectResult? Validate(PartnerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("廠商名稱 (Name) is required.");
        if (string.IsNullOrWhiteSpace(request.AppKey))
            return BadRequest("關鍵字 (AppKey) is required.");
        if (string.IsNullOrWhiteSpace(request.NameOnPartnerMenu))
            return BadRequest("廠商選單顯示名稱 (NameOnPartnerMenu) is required.");
        if (string.IsNullOrWhiteSpace(request.NameOnCourseDetailPage))
            return BadRequest("課程明細頁顯示名稱 (NameOnCourseDetailPage) is required.");
        return null;
    }
}
