using Chet.Admin.BuildingBlocks.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.BuildingBlocks.Infrastructure;

/// <summary>
/// 服务间 HttpClient 扩展：为内部调用自动附加共享令牌请求头。
/// </summary>
public static class HttpClientExtensions
{
    /// <summary>
    /// 为内部接口调用附加 X-Internal-Token 头（取自配置 Internal:SharedToken；未配置时不附加，与网关侧 Development 放行策略匹配）。
    /// </summary>
    public static IHttpClientBuilder WithInternalServiceToken(this IHttpClientBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        var token = configuration[InternalServiceDefaults.SectionName + ":SharedToken"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            builder.ConfigureHttpClient(client =>
                client.DefaultRequestHeaders.Add(InternalServiceDefaults.HeaderName, token));
        }

        return builder;
    }
}
