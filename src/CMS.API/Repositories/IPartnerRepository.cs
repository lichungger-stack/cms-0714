using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IPartnerRepository
{
    Task<IEnumerable<Partner>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query, CancellationToken ct = default);
    Task<Partner?> GetByIdAsync(short pkid, CancellationToken ct = default);
    Task<bool> ExistsAsync(short pkid, CancellationToken ct = default);

    /// <summary>Inserts the partner (pkid is a smallint IDENTITY). Returns the new pkid.</summary>
    Task<short> CreateAsync(PartnerRequest request, CancellationToken ct = default);

    /// <summary>Updates the partner (keyed by pkid — pkid is immutable). Returns rows affected.</summary>
    Task<int> UpdateAsync(PartnerRequest request, CancellationToken ct = default);

    /// <summary>Deletes the partner. Returns rows affected. May throw on FK reference (Course/Certification/PartnerCourseGroup).</summary>
    Task<int> DeleteAsync(short pkid, CancellationToken ct = default);
}
