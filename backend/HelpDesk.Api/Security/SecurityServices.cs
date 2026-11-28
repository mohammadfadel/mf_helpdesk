using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace HelpDesk.Api.Security;

public class PasswordService
{
    private readonly PasswordHasher<UserAccount> _hasher = new();

    public string Hash(UserAccount user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(UserAccount user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
}

public class TokenService(IConfiguration configuration, IHostEnvironment environment)
{
    public const string CookieName = "hd_auth";
    public const string StampClaim = "sst";

    public string Create(UserAccount user)
    {
        var key = RequireKey();
        var minutes = configuration.GetValue("Jwt:ExpiresMinutes", 480);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(StampClaim, user.SecurityStamp)
        };
        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string RequireKey()
    {
        var key = configuration["Jwt:SigningKey"] ?? "";
        if (key.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters. Set JWT_SIGNING_KEY.");
        if (!environment.IsDevelopment() && key.Contains("DEV_ONLY", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Replace the development JWT signing key before running in production.");
        return key;
    }
}

public sealed class ActorContext
{
    public required UserAccount User { get; init; }
    public required HashSet<string> Permissions { get; init; }
    public bool Has(string permission) => Permissions.Contains(permission);
    public bool IsCompany => User.Role is UserRole.SupportAgent or UserRole.SupportManager or UserRole.SystemAdmin;
    public ActorKind Kind => User.Role switch
    {
        UserRole.SupportAgent => ActorKind.Agent,
        UserRole.SupportManager or UserRole.SystemAdmin => ActorKind.Manager,
        _ => ActorKind.Customer
    };

    public void Require(string permission)
    {
        if (!Has(permission))
            throw AppException.Forbidden();
    }
}

public class ActorContextFactory(AppDbContext db, IHttpContextAccessor http)
{
    private ActorContext? _cached;

    public async Task<ActorContext> GetAsync(CancellationToken ct = default)
    {
        if (_cached != null)
            return _cached;

        var principal = http.HttpContext?.User;
        var sub = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var stamp = principal?.FindFirst(TokenService.StampClaim)?.Value;
        if (!long.TryParse(sub, out var userId))
            throw AppException.Unauthorized();

        var user = await db.Users
            .Include(u => u.Organization)
            .Include(u => u.SupportTeam)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null || !user.IsActive || user.SecurityStamp != stamp)
            throw AppException.Unauthorized("Your session is no longer valid. Sign in again.");
        if (user.Organization is { IsActive: false } && user.Role is UserRole.HospitalUser or UserRole.HospitalAdmin)
            throw AppException.Forbidden("Your organization is inactive. Contact the support company.");

        var codes = await db.RolePermissions
            .Where(x => x.RoleId == user.Role)
            .Select(x => x.Permission.Code)
            .ToListAsync(ct);

        _cached = new ActorContext
        {
            User = user,
            Permissions = codes.ToHashSet(StringComparer.Ordinal)
        };
        return _cached;
    }
}

public class AuditService(AppDbContext db, IHttpContextAccessor http)
{
    public void Add(ActorContext? actor, string action, string entityType, string? entityId, long? organizationId, object? details = null) =>
        Add(actor?.User.Id, action, entityType, entityId, organizationId, details);

    public void Add(long? actorId, string action, string entityType, string? entityId, long? organizationId, object? details = null)
    {
        string? json = null;
        if (details != null)
        {
            json = JsonSerializer.Serialize(details);
            if (json.Length > 4000)
                json = json[..4000];
        }

        db.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OrganizationId = organizationId,
            Details = json,
            IpAddress = http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = DateTimeOffset.UtcNow
        });
    }
}

public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    static ApiJson()
    {
        Options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    }
}
