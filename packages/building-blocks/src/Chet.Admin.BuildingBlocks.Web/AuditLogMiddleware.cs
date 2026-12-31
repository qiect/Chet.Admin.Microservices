using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;

namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 操作审计中间件：记录已认证用户发往 /api/v1 的写操作，经 Outbox 事件异步持久化到 Audit 服务。
/// </summary>
public sealed class AuditLogMiddleware
{
    private static readonly string[] SensitiveKeys =
    [
        "password", "token", "secret", "captcha", "apikey", "api_key", "authorization",
    ];

    private static readonly Dictionary<string, string> ModuleMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["users"] = "User",
        ["roles"] = "Role",
        ["menus"] = "Menu",
        ["departments"] = "Department",
        ["dictionaries"] = "Dictionary",
        ["auth"] = "Auth",
        ["auditlogs"] = "AuditLog",
        ["files"] = "File",
        ["notifications"] = "Notification",
        ["dashboard"] = "Dashboard",
        ["onlineusers"] = "OnlineUser",
    };

    private static readonly Dictionary<string, string> ModuleLabelMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["User"] = "用户管理",
        ["Role"] = "角色管理",
        ["Menu"] = "菜单管理",
        ["Department"] = "部门管理",
        ["Dictionary"] = "字典管理",
        ["Auth"] = "认证授权",
        ["AuditLog"] = "审计日志",
        ["File"] = "文件管理",
        ["Notification"] = "通知管理",
        ["Dashboard"] = "仪表盘",
        ["OnlineUser"] = "在线用户",
    };

    private static readonly Dictionary<string, string> ActionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["POST"] = "Create",
        ["PUT"] = "Update",
        ["PATCH"] = "Update",
        ["DELETE"] = "Delete",
    };

    private static readonly Dictionary<string, string> ActionLabelMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Create"] = "新增",
        ["Update"] = "修改",
        ["Delete"] = "删除",
        ["Login"] = "登录",
        ["Logout"] = "退出登录",
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLogMiddleware> _logger;

    public AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/v", StringComparison.OrdinalIgnoreCase)
            || HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method))
        {
            await _next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        string? requestData = null;
        if (!context.Request.HasFormContentType
            && context.Request.ContentLength is > 0 and <= 100_000
            && context.Request.Body.CanSeek)
        {
            context.Request.Body.Position = 0;
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            requestData = RedactRequestBody(await reader.ReadToEndAsync());
            context.Request.Body.Position = 0;
        }

        Exception? unhandledException = null;
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            unhandledException = ex;
        }

        stopwatch.Stop();

        var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirst("sub");
        if (userIdClaim != null && int.TryParse(userIdClaim.Value, out var userId) && userId > 0)
        {
            var userName = context.User.FindFirst(ClaimTypes.Name)?.Value
                ?? context.User.FindFirst("name")?.Value
                ?? $"用户{userId}";
            var httpMethod = context.Request.Method;
            var statusCode = unhandledException != null ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var controllerName = segments.Length >= 3 ? segments[2] : string.Empty;
            var module = ModuleMap.TryGetValue(controllerName, out var mapped) ? mapped : controllerName;
            var action = ActionMap.TryGetValue(httpMethod, out var mappedAction) ? mappedAction : httpMethod;
            if (controllerName.Equals("auth", StringComparison.OrdinalIgnoreCase))
            {
                var lastSegment = segments.Length > 0 ? segments[^1].ToLowerInvariant() : string.Empty;
                action = lastSegment switch
                {
                    "login" => "Login",
                    "logout" => "Logout",
                    _ => action,
                };
            }

            var moduleLabel = ModuleLabelMap.TryGetValue(module, out var ml) ? ml : module;
            var actionLabel = ActionLabelMap.TryGetValue(action, out var al) ? al : action;
            if (requestData is { Length: > 2000 })
            {
                requestData = requestData[..2000] + "...(truncated)";
            }

            var auditEvent = new AuditLogRecordedIntegrationEvent
            {
                UserId = userId,
                UserName = userName,
                Action = action,
                Module = module,
                Description = $"{moduleLabel} - {actionLabel}",
                HttpMethod = httpMethod,
                RequestPath = path,
                RequestData = requestData,
                StatusCode = statusCode,
                ClientIp = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                UserAgent = context.Request.Headers.UserAgent.ToString(),
                Duration = stopwatch.ElapsedMilliseconds,
                OperatedAt = DateTime.UtcNow,
            };

            await RecordAsync(scopeFactory, auditEvent);
        }

        if (unhandledException != null)
        {
            ExceptionDispatchInfo.Capture(unhandledException).Throw();
        }
    }

    private async Task RecordAsync(IServiceScopeFactory scopeFactory, AuditLogRecordedIntegrationEvent auditEvent)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var outbox = scope.ServiceProvider.GetService<IEventOutbox>();
            var dbContext = scope.ServiceProvider.GetService<ChetDbContext>();
            if (outbox is null || dbContext is null)
            {
                return;
            }

            await outbox.EnqueueAsync(auditEvent);
            await dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue audit log for {Method} {Path}", auditEvent.HttpMethod, auditEvent.RequestPath);
        }
    }

    private static string? RedactRequestBody(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return body;
        }

        try
        {
            var node = JsonNode.Parse(body);
            RedactNode(node);
            return node?.ToJsonString();
        }
        catch (JsonException)
        {
            return body;
        }
    }

    private static void RedactNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(pair => pair.Key).ToList())
                {
                    if (SensitiveKeys.Any(sensitive => key.Contains(sensitive, StringComparison.OrdinalIgnoreCase)))
                    {
                        obj[key] = "***";
                    }
                    else
                    {
                        RedactNode(obj[key]);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    RedactNode(item);
                }

                break;
        }
    }
}
