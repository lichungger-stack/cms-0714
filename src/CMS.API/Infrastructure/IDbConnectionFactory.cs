using System.Data;

namespace CMS.API.Infrastructure;

/// <summary>
/// Creates open <see cref="IDbConnection"/> instances against the CMS database.
/// Repositories own their connection lifetime (one connection per operation).
/// </summary>
public interface IDbConnectionFactory
{
    Task<IDbConnection> CreateOpenConnectionAsync(CancellationToken ct = default);
}
