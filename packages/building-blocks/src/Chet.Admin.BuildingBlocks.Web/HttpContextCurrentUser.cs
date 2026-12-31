using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Chet.Admin.BuildingBlocks.Application.Abstractions;

namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 基于 HttpContext 的当前用户读取实现。
/// </summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public int? UserId
    {
        get
        {
            var value = FindClaim(ClaimTypes.NameIdentifier) ?? FindClaim(JwtRegisteredClaimNames.Sub);
            return int.TryParse(value, out var userId) ? userId : null;
        }
    }

    public string? Name => FindClaim(ClaimTypes.Name) ?? FindClaim(JwtRegisteredClaimNames.UniqueName) ?? FindClaim("name");

    public string? Email => FindClaim(ClaimTypes.Email) ?? FindClaim(JwtRegisteredClaimNames.Email);

    private string? FindClaim(string type) => _httpContextAccessor.HttpContext?.User.FindFirstValue(type);
}

/// <summary>
/// 从请求上下文读取 correlationId。
/// </summary>
public sealed class HttpCorrelationContext : ICorrelationContext
{
    public const string ItemKey = "CorrelationId";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCorrelationContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? CorrelationId => _httpContextAccessor.HttpContext?.Items[ItemKey] as string;
}
