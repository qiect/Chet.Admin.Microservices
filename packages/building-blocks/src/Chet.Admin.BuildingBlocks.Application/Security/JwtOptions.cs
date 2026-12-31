namespace Chet.Admin.BuildingBlocks.Application.Security;

/// <summary>
/// 服务间共享的 JWT 配置（签名密钥、签发方和受众需在网关与所有服务间保持一致）。
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const string DevelopmentSecret = "dev-only-secret-key-change-me-before-production-123456";

    public string Issuer { get; set; } = "Chet.Admin";

    public string Audience { get; set; } = "Chet.Admin.Services";

    public string SecretKey { get; set; } = DevelopmentSecret;

    public int AccessTokenMinutes { get; set; } = 30;

    public int RefreshTokenDays { get; set; } = 7;
}
