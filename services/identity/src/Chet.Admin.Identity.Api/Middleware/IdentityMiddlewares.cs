using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Identity.Application.Services;
using Chet.Admin.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Identity.Api.Middleware;

/// <summary>
/// 在线用户活跃时间刷新。
/// </summary>
public sealed class OnlineUserTrackingMiddleware
{
    private readonly RequestDelegate _next;

    public OnlineUserTrackingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, OnlineUserService onlineUserService)
    {
        await _next(context);
        var claim = context.User.FindFirst(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirst(JwtRegisteredClaimNames.Sub);
        if (claim != null && int.TryParse(claim.Value, out var userId))
        {
            onlineUserService.UpdateActivity(userId);
        }
    }
}

/// <summary>
/// 强制修改密码拦截（Identity 服务本地实现，读取 JWT 校验阶段写入的标记）。
/// </summary>
public sealed class IdentityPasswordChangeRequiredMiddleware
{
    private const string FlagKey = "MustChangePassword";

    private static readonly string[] AllowedPathSuffixes =
    [
        "/auth/change-password",
        "/auth/force-change-password",
        "/auth/logout",
        "/auth/user-info",
        "/auth/profile",
        "/auth/captcha",
    ];

    private readonly RequestDelegate _next;

    public IdentityPasswordChangeRequiredMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && context.Items.TryGetValue(FlagKey, out var flag)
            && flag is true)
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (!AllowedPathSuffixes.Any(suffix => path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(ApiResponse.Error("密码已过期或需要修改，请先修改密码", StatusCodes.Status403Forbidden));
                return;
            }
        }

        await _next(context);
    }
}

/// <summary>
/// Identity 专属 JWT 校验：检查用户存在、令牌版本与强制下线黑名单，并写入强制改密标记。
/// </summary>
public static class IdentityJwtValidationExtensions
{
    public static IServiceCollection AddIdentityTokenValidation(this IServiceCollection services)
    {
        services.AddOptions<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
                Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
            .Configure<Microsoft.Extensions.Options.IOptions<Chet.Admin.BuildingBlocks.Application.Security.JwtOptions>>((options, _) =>
            {
                var previous = options.Events;
                options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
                {
                    OnMessageReceived = previous.OnMessageReceived,
                    OnChallenge = previous.OnChallenge,
                    OnForbidden = previous.OnForbidden,
                    OnTokenValidated = async context =>
                    {
                        if (previous.OnTokenValidated != null)
                        {
                            await previous.OnTokenValidated(context);
                        }

                        var principal = context.Principal;
                        if (principal is null)
                        {
                            return;
                        }

                        var claim = principal.FindFirst(ClaimTypes.NameIdentifier) ?? principal.FindFirst(JwtRegisteredClaimNames.Sub);
                        if (claim == null || !int.TryParse(claim.Value, out var userId))
                        {
                            context.Fail("Invalid user id claim.");
                            return;
                        }

                        var httpContext = context.HttpContext;
                        var dbContext = httpContext.RequestServices.GetRequiredService<IdentityDbContext>();
                        var user = await dbContext.Users.AsNoTracking()
                            .FirstOrDefaultAsync(u => u.Id == userId, httpContext.RequestAborted);
                        if (user is null)
                        {
                            context.Fail("User no longer exists.");
                            return;
                        }

                        var versionClaim = principal.FindFirst("token_version")?.Value;
                        if (!int.TryParse(versionClaim, out var tokenVersion) || tokenVersion != user.TokenVersion)
                        {
                            context.Fail("Token has been revoked.");
                            return;
                        }

                        var onlineUsers = httpContext.RequestServices.GetRequiredService<OnlineUserService>();
                        if (context.SecurityToken != null && onlineUsers.IsTokenRevoked(userId, context.SecurityToken.ValidFrom))
                        {
                            context.Fail("Token has been revoked.");
                            return;
                        }

                        httpContext.Items["MustChangePassword"] = user.MustChangePassword;
                    },
                };
            });
        return services;
    }
}
