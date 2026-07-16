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

    /// <summary>Slim AppRole list for the AppUser role multiselect.</summary>
    [HttpGet("app-roles")]
    public async Task<IActionResult> GetAppRoles(CancellationToken ct)
        => Ok(await _repo.GetAppRolesAsync(ct));

    /// <summary>Slim PublishStatus list for Course/Promotion status dropdowns.</summary>
    [HttpGet("publish-statuses")]
    public async Task<IActionResult> GetPublishStatuses(CancellationToken ct)
        => Ok(await _repo.GetPublishStatusesAsync(ct));

    /// <summary>Slim Partner list for Course/Certification/PartnerCourseGroup dropdowns.</summary>
    [HttpGet("partners")]
    public async Task<IActionResult> GetPartners(CancellationToken ct)
        => Ok(await _repo.GetPartnersAsync(ct));

    /// <summary>Slim CourseGroup list for Course/PartnerCourseGroup dropdowns.</summary>
    [HttpGet("course-groups")]
    public async Task<IActionResult> GetCourseGroups(CancellationToken ct)
        => Ok(await _repo.GetCourseGroupsAsync(ct));

    /// <summary>Slim Certification list for the Course certification multiselect.</summary>
    [HttpGet("certifications")]
    public async Task<IActionResult> GetCertifications(CancellationToken ct)
        => Ok(await _repo.GetCertificationsAsync(ct));

    /// <summary>Slim JobCategory list for the Course job-category multiselect.</summary>
    [HttpGet("job-categories")]
    public async Task<IActionResult> GetJobCategories(CancellationToken ct)
        => Ok(await _repo.GetJobCategoriesAsync(ct));

    /// <summary>Slim TrainingCenter list for the FeaturedPromoItem board tabs.</summary>
    [HttpGet("training-centers")]
    public async Task<IActionResult> GetTrainingCenters(CancellationToken ct)
        => Ok(await _repo.GetTrainingCentersAsync(ct));

    /// <summary>
    /// Promotion2 PromoCode search for the FeaturedPromoItem autocomplete — the only lookup here
    /// that takes a term, because Promotion2 is unbounded. Blank term = the first page of codes.
    /// </summary>
    [HttpGet("promo-codes")]
    public async Task<IActionResult> GetPromoCodes([FromQuery] string? term, CancellationToken ct)
        => Ok(await _repo.GetPromoCodesAsync(term, ct: ct));
}
