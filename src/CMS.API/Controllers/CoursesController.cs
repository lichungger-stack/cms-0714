using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/courses")]
public class CoursesController : ControllerBase
{
    private readonly ICourseRepository _repo;
    private readonly ILookupRepository _lookups;
    private readonly ICoursePdfComposer _pdf;

    public CoursesController(ICourseRepository repo, ILookupRepository lookups, ICoursePdfComposer pdf)
    {
        _repo = repo;
        _lookups = lookups;
        _pdf = pdf;
    }

    /// <summary>All courses (default list, ordered by DisplayOrder).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Course>>> GetAll(CancellationToken ct)
        => Ok(await _repo.GetAllAsync(ct));

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<Course>>> Query(
        [FromBody] CourseQuery query, CancellationToken ct)
        => Ok(await _repo.QueryAsync(query, ct));

    /// <summary>Single course by pkid (int IDENTITY PK), including its N-N pkid lists.</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<Course>> GetById(int id, CancellationToken ct)
    {
        var course = await _repo.GetByIdAsync(id, ct);
        return course is null ? NotFound() : Ok(course);
    }

    /// <summary>
    /// External-facing one-pager PDF of the course (logo header, key fields, certification and
    /// job-category labels, and — for a published course — a QR to the public page). 404 if the
    /// course id does not resolve. Protected by the global fallback policy like the rest of the
    /// controller (401 without a Bearer token).
    /// </summary>
    [HttpGet("{id}/pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPdf(int id, CancellationToken ct)
    {
        var course = await _repo.GetByIdAsync(id, ct);
        if (course is null) return NotFound();

        // The course row carries N-N pkids only — resolve them to the same labels the detail page
        // shows, reusing CertificationLookup.Label / JobCategory.Description. Mirror the detail
        // page's `?? '#'+pkid` fallback so a since-deleted lookup renders '#<pkid>', not a crash.
        var certifications = (await _lookups.GetCertificationsAsync(ct)).ToDictionary(x => x.Pkid, x => x.Label);
        var jobCategories = (await _lookups.GetJobCategoriesAsync(ct)).ToDictionary(x => x.Pkid, x => x.Description);

        var certLabels = course.CertificationPkids
            .Select(pkid => certifications.TryGetValue(pkid, out var label) ? label : $"#{pkid}")
            .ToList();
        var jobLabels = course.JobCategoryPkids
            .Select(pkid => jobCategories.TryGetValue(pkid, out var label) ? label : $"#{pkid}")
            .ToList();

        // The QR points at the public Course/Show page, which 404s for an unpublished course — pass
        // an empty array there so the composer omits it. The client also gates the button on publish
        // status; this keeps the endpoint defensive if it is called directly.
        byte[] qr = course.IsPublished
            ? CourseQrCode.Png(CourseQrCode.PublicCourseUrl(course.Pkid, course.CourseId))
            : [];

        var bytes = _pdf.Compose(course, certLabels, jobLabels, qr);

        return File(bytes, "application/pdf", PdfFileName(course.CourseId));
    }

    // CourseId is varchar(50) and may hold a space or slash. Strip control chars and path
    // separators so the download name is clean and header-injection-safe; ASP.NET Core adds the
    // RFC5987 filename* (UTF-8) encoding for any remaining non-ASCII on its own.
    private static string PdfFileName(string courseId)
    {
        var cleaned = new string(courseId.Where(ch => !char.IsControl(ch)).ToArray())
            .Replace('/', '-').Replace('\\', '-').Trim();
        return $"{(cleaned.Length == 0 ? "course" : cleaned)}.pdf";
    }

    /// <summary>Create a course. 400 if a required field is missing. pkid is server-assigned.</summary>
    [HttpPost]
    public async Task<ActionResult<Course>> Create([FromBody] CourseRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        var pkid = await _repo.CreateAsync(request, ct);
        var created = await _repo.GetByIdAsync(pkid, ct);
        return CreatedAtAction(nameof(GetById), new { id = pkid }, created);
    }

    /// <summary>Update a course (keyed by pkid in the body — pkid is immutable).</summary>
    [HttpPut]
    public async Task<ActionResult<Course>> Update([FromBody] CourseRequest request, CancellationToken ct)
    {
        if (Validate(request) is { } bad) return bad;

        if (!await _repo.ExistsAsync(request.Pkid, ct))
            return NotFound();

        await _repo.UpdateAsync(request, ct);
        return Ok(await _repo.GetByIdAsync(request.Pkid, ct));
    }

    /// <summary>Delete a course. 409 if it is still referenced by a CourseFAQ/CourseRelatedLink/HotCourse (FK constraint).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            var rows = await _repo.DeleteAsync(id, ct);
            return rows == 0 ? NotFound() : NoContent();
        }
        catch (SqlException ex) when (ex.Number == 547) // FK constraint violation.
        {
            return Conflict($"Course pkid '{id}' is still referenced and cannot be deleted.");
        }
    }

    // Required-field validation shared by Create/Update. The FK pkids and the numeric/date
    // columns are non-nullable value types, so model binding already guarantees a value —
    // only the NOT NULL strings and the date ordering need checking here.
    private BadRequestObjectResult? Validate(CourseRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return BadRequest("課程名稱 (Title) is required.");
        if (string.IsNullOrWhiteSpace(request.CourseId))
            return BadRequest("簡介代碼 (CourseId) is required.");
        if (string.IsNullOrWhiteSpace(request.ProdCourseId))
            return BadRequest("科目代碼 (ProdCourseId) is required.");
        if (string.IsNullOrWhiteSpace(request.FriendlyUrl))
            return BadRequest("友善網址 (FriendlyUrl) is required.");
        if (request.ScheduleOff < request.ScheduleOn)
            return BadRequest("下架日期 (ScheduleOff) cannot be earlier than 上架日期 (ScheduleOn).");
        return null;
    }
}
