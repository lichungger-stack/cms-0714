using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ICourseGroupRepository
{
    Task<IEnumerable<CourseGroup>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<CourseGroup>> QueryAsync(CourseGroupQuery query, CancellationToken ct = default);
    Task<CourseGroup?> GetByIdAsync(short pkid, CancellationToken ct = default);
    Task<bool> ExistsAsync(short pkid, CancellationToken ct = default);

    /// <summary>Inserts the course group (pkid is a smallint IDENTITY). Returns the new pkid.</summary>
    Task<short> CreateAsync(CourseGroupRequest request, CancellationToken ct = default);

    /// <summary>Updates the course group (keyed by pkid — pkid is immutable). Returns rows affected.</summary>
    Task<int> UpdateAsync(CourseGroupRequest request, CancellationToken ct = default);

    /// <summary>Deletes the course group. Returns rows affected. May throw on FK reference (PartnerCourseGroup).</summary>
    Task<int> DeleteAsync(short pkid, CancellationToken ct = default);
}
