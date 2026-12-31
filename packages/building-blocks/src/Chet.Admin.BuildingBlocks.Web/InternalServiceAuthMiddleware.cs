using System.Security.Cryptography;
using System.Text;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 内部接口共享令牌配置。
/// </summary>
public sealed class InternalServiceOptions
{
    public const string SectionName = InternalServiceDefaults.SectionName;

    /// <summary>
    /// 服务间共享令牌。为空时 Development 放行（本地联调），Production 一律拒绝（fail-closed）。
    /// </summary>
    public string SharedToken { get; set; } = string.Empty;
}

/// <summary>
/// 内部接口防护：/internal/* 请求必须携带与 Internal:SharedToken 一致的 X-Internal-Token 头。
/// 用于防止内部接口（用户枚举、令牌失效、数据范围解析）被未授权访问；生产环境同时建议以网络策略限制服务间入口。
/// </summary>
public sealed class InternalServiceAuthMiddleware
{
    private const string PathPrefix = "/internal";

    private readonly RequestDelegate _next;
    private readonly ILogger<InternalServiceAuthMiddleware> _logger;

    public InternalServiceAuthMiddleware(RequestDelegate next, ILogger<InternalServiceAuthMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IOptionsMonitor<InternalServiceOptions> optionsMonitor)
    {
        if (context.Request.Path.StartsWithSegments(PathPrefix, StringComparison.OrdinalIgnoreCase)
            && !IsAllowedAsync(context, optionsMonitor.CurrentValue.SharedToken))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(ApiResponse.Error("内部接口拒绝访问", StatusCodes.Status403Forbidden)).ConfigureAwait(false);
            return;
        }

        await _next(context).ConfigureAwait(false);
    }

    private bool IsAllowedAsync(HttpContext context, string configuredToken)
    {
        if (string.IsNullOrWhiteSpace(configuredToken))
        {
            var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
            if (environment.IsProduction())
            {
                _logger.LogError(
                    "Internal endpoints are blocked: Internal:SharedToken is not configured in Production. Set the token via environment variable Internal__SharedToken.");
                return false;
            }

            return true;
        }

        var provided = context.Request.Headers[InternalServiceDefaults.HeaderName].ToString();
        return FixedTimeEquals(provided, configuredToken);
    }

    private static bool FixedTimeEquals(string provided, string configured)
    {
        var providedBytes = Encoding.UTF8.GetBytes(provided ?? string.Empty);
        var configuredBytes = Encoding.UTF8.GetBytes(configured);
        return providedBytes.Length == configuredBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, configuredBytes);
    }
}
