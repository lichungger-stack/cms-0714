using System.Text;
using CMS.API.Repositories;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Infrastructure;

/// <summary>
/// Supplies the HS256 key that <c>AddJwtBearer</c> validates incoming tokens against — the same
/// <c>symmetricSecurityKey</c> from SysConfig that <see cref="JwtTokenFactory"/> signs with, so
/// issue and validate can never drift onto different secrets.
/// <para>
/// This exists because the key is a **runtime** value in the database, while
/// <see cref="TokenValidationParameters"/> is built once at startup. Reading SysConfig eagerly at
/// startup would make the whole API fail to boot whenever SQL Server is down, so the key is
/// instead fetched on the first token that needs validating and cached for the process lifetime.
/// </para>
/// </summary>
public sealed class SigningKeyProvider
{
    private readonly IServiceScopeFactory _scopes;
    private readonly Lazy<SecurityKey> _key;

    public SigningKeyProvider(IServiceScopeFactory scopes)
    {
        _scopes = scopes;

        // PublicationOnly, deliberately: it does NOT cache exceptions. With the default
        // ExecutionAndPublication, one failed read (SQL Server briefly down) would be memoised and
        // every later request would keep throwing that first exception until the process restarted.
        // The trade-off is that concurrent cold requests may each run Load(); that is idempotent —
        // one value wins and the rest are discarded.
        _key = new Lazy<SecurityKey>(Load, LazyThreadSafetyMode.PublicationOnly);
    }

    /// <summary>
    /// The cached signing key. A rotated SysConfig key is NOT picked up until restart — the same
    /// staleness the issuing side has no equivalent of, since it re-reads per login.
    /// </summary>
    public SecurityKey Key => _key.Value;

    private SecurityKey Load()
    {
        // AuthRepository is scoped; this provider is a singleton, so it needs its own scope.
        using var scope = _scopes.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IAuthRepository>();

        // Sync-over-async on the cold path only. There is no synchronisation context in ASP.NET
        // Core, so this blocks a thread for one query rather than deadlocking.
        var key = repo.GetSigningKeyAsync().GetAwaiter().GetResult();
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }
}
