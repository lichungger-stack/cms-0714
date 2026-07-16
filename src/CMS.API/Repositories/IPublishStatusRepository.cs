using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IPublishStatusRepository
{
    Task<IEnumerable<PublishStatus>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<PublishStatus>> QueryAsync(PublishStatusQuery query, CancellationToken ct = default);
    Task<PublishStatus?> GetByIdAsync(byte pkid, CancellationToken ct = default);
    Task<bool> ExistsAsync(byte pkid, CancellationToken ct = default);

    /// <summary>Inserts the status (pkid is user-supplied, no IDENTITY). Returns rows affected.</summary>
    Task<int> CreateAsync(PublishStatusRequest request, CancellationToken ct = default);

    /// <summary>Updates the status (keyed by pkid — pkid is immutable). Returns rows affected.</summary>
    Task<int> UpdateAsync(PublishStatusRequest request, CancellationToken ct = default);

    /// <summary>Deletes the status. Returns rows affected. May throw on FK reference (Course/Promotion).</summary>
    Task<int> DeleteAsync(byte pkid, CancellationToken ct = default);
}
