using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CMS.API.Models;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Infrastructure;

/// <summary>
/// Builds the signed JWT access token issued by <c>POST /api/Auth/login</c>.
/// </summary>
public sealed class JwtTokenFactory
{
    /// <summary>Token lifetime: the token expires 24 hours after it is issued.</summary>
    public const int TokenLifetimeHours = 24;

    /// <summary>HS256 requires a 256-bit (32-byte) key. The live SysConfig key is exactly this long.</summary>
    private const int MinimumKeyBytes = 32;

    // Claim types are written verbatim (see Create), so these are exactly what lands in the
    // payload. A future [Authorize(Roles = ...)] must set TokenValidationParameters.RoleClaimType
    // to RoleClaimType below, since "role" is not the .NET default ClaimTypes.Role URI.
    public const string RoleClaimType = "role";
    public const string UserIdClaimType = "userId";
    public const string UserNameClaimType = "userName";

    /// <summary>
    /// Signs a token for an already-authenticated user. <paramref name="signingKey"/> is the
    /// runtime secret from SysConfig — never a compile-time constant.
    /// </summary>
    public string Create(AuthenticatedUser user, string signingKey)
    {
        var keyBytes = Encoding.UTF8.GetBytes(signingKey);
        if (keyBytes.Length < MinimumKeyBytes)
        {
            // Reports the length only — never the key itself, since this can reach a log.
            throw new InvalidOperationException(
                $"The JWT signing key must be at least {MinimumKeyBytes} bytes for HS256; got {keyBytes.Length}.");
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);

        var issuedAt = DateTime.UtcNow;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(UserIdClaimType, user.UserId),
            new(UserNameClaimType, user.UserName),
        };
        claims.AddRange(user.RoleIds.Select(roleId => new Claim(RoleClaimType, roleId)));

        // Constructing JwtSecurityToken directly (rather than via SecurityTokenDescriptor) writes
        // the claim types verbatim, with no outbound short-name remapping to reason about.
        var token = new JwtSecurityToken(
            claims: claims,
            notBefore: issuedAt,
            expires: issuedAt.AddHours(TokenLifetimeHours),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
