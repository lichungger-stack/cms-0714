using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ILookupRepository
{
    Task<IEnumerable<AppUserLookup>> GetAppUsersAsync(CancellationToken ct = default);
    Task<IEnumerable<AppRoleLookup>> GetAppRolesAsync(CancellationToken ct = default);
    Task<IEnumerable<PublishStatusLookup>> GetPublishStatusesAsync(CancellationToken ct = default);
    Task<IEnumerable<PartnerLookup>> GetPartnersAsync(CancellationToken ct = default);
    Task<IEnumerable<CourseGroupLookup>> GetCourseGroupsAsync(CancellationToken ct = default);
    Task<IEnumerable<CertificationLookup>> GetCertificationsAsync(CancellationToken ct = default);
    Task<IEnumerable<JobCategoryLookup>> GetJobCategoriesAsync(CancellationToken ct = default);
    Task<IEnumerable<TrainingCenterLookup>> GetTrainingCentersAsync(CancellationToken ct = default);

    /// <summary>
    /// Promotion2 rows whose PromoCode matches <paramref name="term"/>, capped for autocomplete.
    /// A blank term returns the first <paramref name="take"/> codes.
    /// </summary>
    Task<IEnumerable<PromoCodeLookup>> GetPromoCodesAsync(
        string? term, int take = 20, CancellationToken ct = default);
}
