using System.Security.Claims;
using Chet.Admin.BuildingBlocks.Web.Responses;

namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 强制修改密码拦截：Identity 校验阶段写入 HttpContext.Items["MustChangePassword"]，其他服务依据 JWT 中 must_change_password 声明，
/// 命中时限制除认证与资料相关端点外的访问。
/// </summary>
public sealed class PasswordChangeRequiredMiddleware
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

    public PasswordChangeRequiredMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && ((context.Items.TryGetValue(FlagKey, out var flag) && flag is true)
                || string.Equals(context.User.FindFirst("must_change_password")?.Value, "true", StringComparison.OrdinalIgnoreCase)))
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
