using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppRoleRepository
{
    Task<IEnumerable<AppRole>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query, CancellationToken ct = default);
    Task<AppRole?> GetByIdAsync(string roleId, CancellationToken ct = default);
    Task<bool> ExistsAsync(string roleId, CancellationToken ct = default);

    /// <summary>Creates the role and its AppUserRole rows. Returns the new IDENTITY pkid.</summary>
    Task<int> CreateAsync(AppRoleRequest request, CancellationToken ct = default);

    /// <summary>Updates the role (keyed by RoleId) and re-syncs its AppUserRole rows. Returns rows affected.</summary>
    Task<int> UpdateAsync(AppRoleRequest request, CancellationToken ct = default);

    /// <summary>Deletes the role and its AppUserRole rows. Returns rows affected.</summary>
    Task<int> DeleteAsync(string roleId, CancellationToken ct = default);
}
