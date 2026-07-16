using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppUserRepository
{
    Task<IEnumerable<AppUser>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query, CancellationToken ct = default);
    Task<AppUser?> GetByIdAsync(string userId, CancellationToken ct = default);
    Task<bool> ExistsAsync(string userId, CancellationToken ct = default);

    /// <summary>
    /// Creates the user and its AppUserRole rows. The server sets PasswordHash from the
    /// default password in SysConfig. Returns the new IDENTITY pkid.
    /// </summary>
    Task<int> CreateAsync(AppUserRequest request, CancellationToken ct = default);

    /// <summary>
    /// Updates the user (keyed by UserId) and re-syncs its AppUserRole rows.
    /// PasswordHash is left untouched. Returns rows affected.
    /// </summary>
    Task<int> UpdateAsync(AppUserRequest request, CancellationToken ct = default);

    /// <summary>Deletes the user and its AppUserRole rows. Returns rows affected.</summary>
    Task<int> DeleteAsync(string userId, CancellationToken ct = default);

    /// <summary>
    /// Resets the user's password to the default (from SysConfig) and stamps
    /// PasswordUpdatedTime. Returns rows affected (0 if the user does not exist).
    /// </summary>
    Task<int> ResetPasswordAsync(string userId, CancellationToken ct = default);
}
