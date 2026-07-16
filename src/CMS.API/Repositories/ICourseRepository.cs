using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ICourseRepository
{
    Task<IEnumerable<Course>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<Course>> QueryAsync(CourseQuery query, CancellationToken ct = default);

    /// <summary>Single course including its Certification / JobCategory pkid lists.</summary>
    Task<Course?> GetByIdAsync(int pkid, CancellationToken ct = default);

    Task<bool> ExistsAsync(int pkid, CancellationToken ct = default);

    /// <summary>Inserts the course (pkid is an int IDENTITY) and syncs both junctions. Returns the new pkid.</summary>
    Task<int> CreateAsync(CourseRequest request, CancellationToken ct = default);

    /// <summary>Updates the course (keyed by pkid — pkid is immutable) and syncs both junctions. Returns rows affected.</summary>
    Task<int> UpdateAsync(CourseRequest request, CancellationToken ct = default);

    /// <summary>Deletes the course. Returns rows affected. May throw on FK reference (CourseFAQ/CourseRelatedLink/HotCourse).</summary>
    Task<int> DeleteAsync(int pkid, CancellationToken ct = default);
}
