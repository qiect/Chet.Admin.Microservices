using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Configuration;
using Chet.Admin.Identity.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Identity.Application.Services;

public sealed class PasswordService : IPasswordService
{
    private const int WorkFactor = 12;
    private const int MaximumLength = 72;
    private readonly IdentitySecurityOptions _options;

    public PasswordService(IOptions<IdentitySecurityOptions> options)
    {
        _options = options.Value;
    }

    public string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException("Password cannot be empty", nameof(password));
        }

        if (password.Length < 6)
        {
            throw new ArgumentException("Password must be at least 6 characters", nameof(password));
        }

        return BCrypt.Net.BCrypt.HashPassword(password, workFactor: WorkFactor);
    }

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }

    public void Validate(string password)
    {
        var policy = _options.PasswordPolicy ?? new PasswordPolicyOptions();
        var minLength = Math.Max(6, policy.MinLength);
        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength)
        {
            throw new BadRequestException($"密码长度不能少于 {minLength} 位");
        }

        if (password.Length > MaximumLength)
        {
            throw new BadRequestException($"密码长度不能超过 {MaximumLength} 位");
        }

        if (policy.RequireUppercase && !password.Any(char.IsUpper))
        {
            throw new BadRequestException("密码必须包含大写字母");
        }

        if (policy.RequireLowercase && !password.Any(char.IsLower))
        {
            throw new BadRequestException("密码必须包含小写字母");
        }

        if (policy.RequireDigit && !password.Any(char.IsDigit))
        {
            throw new BadRequestException("密码必须包含数字");
        }

        if (policy.RequireSpecialChar && password.All(char.IsLetterOrDigit))
        {
            throw new BadRequestException("密码必须包含特殊字符");
        }
    }

    public bool IsPasswordChangeRequired(User user)
    {
        if (user.MustChangePassword)
        {
            return true;
        }

        var days = _options.PasswordPolicy?.ExpirationDays ?? 0;
        return days > 0 && user.PasswordChangedAt.HasValue
            && (DateTime.UtcNow - user.PasswordChangedAt.Value).TotalDays > days;
    }
}

public static class TokenHashing
{
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

public static class CaptchaSvg
{
    public static string Render(string code)
    {
        const int width = 120;
        const int height = 40;
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}'>");
        sb.Append($"<rect width='{width}' height='{height}' fill='#f0f0f0' rx='4'/>");
        for (var i = 0; i < 3; i++)
        {
            sb.Append($"<line x1='{RandomNumberGenerator.GetInt32(width)}' y1='{RandomNumberGenerator.GetInt32(height)}' x2='{RandomNumberGenerator.GetInt32(width)}' y2='{RandomNumberGenerator.GetInt32(height)}' stroke='#ccc' stroke-width='1'/>");
        }

        for (var i = 0; i < code.Length; i++)
        {
            var x = 15 + i * 25;
            var y = 25 + RandomNumberGenerator.GetInt32(-5, 6);
            var rotate = RandomNumberGenerator.GetInt32(-15, 16);
            var color = $"#{RandomNumberGenerator.GetInt32(0, 128):X2}{RandomNumberGenerator.GetInt32(0, 128):X2}{RandomNumberGenerator.GetInt32(0, 128):X2}";
            sb.Append($"<text x='{x}' y='{y}' font-size='22' font-weight='bold' fill='{color}' transform='rotate({rotate},{x},{y})' font-family='monospace'>{code[i]}</text>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }
}

/// <summary>
/// 内存图形验证码服务：一次性使用，5 分钟过期；单例。
/// </summary>
public sealed class CaptchaService
{
    private const string Chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
    private readonly IMemoryCache _cache;

    public CaptchaService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public (string Id, string Code) Generate()
    {
        var id = Guid.NewGuid().ToString("N");
        var code = new string(Enumerable.Range(0, 4).Select(_ => Chars[RandomNumberGenerator.GetInt32(Chars.Length)]).ToArray());
        _cache.Set($"captcha:{id}", code, TimeSpan.FromMinutes(5));
        return (id, code);
    }

    public bool Validate(string? id, string? code)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(code))
        {
            return false;
        }

        var key = $"captcha:{id}";
        if (_cache.TryGetValue(key, out string? cached))
        {
            _cache.Remove(key);
            return string.Equals(cached, code, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}

/// <summary>
/// 在线用户与强制下线令牌黑名单（单例内存维护）。
/// </summary>
public sealed class OnlineUserService
{
    private static readonly ConcurrentDictionary<int, Contracts.OnlineUserDto> OnlineUsers = new();
    private static readonly ConcurrentDictionary<int, DateTime> RevokedUsers = new();
    private static readonly TimeSpan BlacklistRetention = TimeSpan.FromHours(2);
    private readonly ILogger<OnlineUserService> _logger;

    public OnlineUserService(ILogger<OnlineUserService> logger)
    {
        _logger = logger;
    }

    public void UserOnline(int userId, string userName, string clientIp)
    {
        OnlineUsers[userId] = new Contracts.OnlineUserDto
        {
            UserId = userId,
            UserName = userName,
            ClientIp = clientIp,
            LoginTime = DateTime.UtcNow,
            LastActiveTime = DateTime.UtcNow,
        };
    }

    public void UserOffline(int userId) => OnlineUsers.TryRemove(userId, out _);

    public void ForceOffline(int userId)
    {
        OnlineUsers.TryRemove(userId, out _);
        RevokedUsers[userId] = DateTime.UtcNow;
        _logger.LogInformation("User {UserId} forced offline and added to token blacklist.", userId);
    }

    public bool IsTokenRevoked(int userId, DateTime tokenIssuedAt)
    {
        Cleanup();
        if (!RevokedUsers.TryGetValue(userId, out var revokedAt))
        {
            return false;
        }

        var issuedUtc = tokenIssuedAt.Kind == DateTimeKind.Utc ? tokenIssuedAt : tokenIssuedAt.ToUniversalTime();
        return issuedUtc < revokedAt;
    }

    public void UpdateActivity(int userId)
    {
        if (OnlineUsers.TryGetValue(userId, out var info))
        {
            info.LastActiveTime = DateTime.UtcNow;
        }
    }

    public List<Contracts.OnlineUserDto> GetOnlineUsers()
    {
        var threshold = DateTime.UtcNow.AddMinutes(-30);
        foreach (var pair in OnlineUsers)
        {
            if (pair.Value.LastActiveTime < threshold)
            {
                OnlineUsers.TryRemove(pair.Key, out _);
            }
        }

        return OnlineUsers.Values.OrderByDescending(x => x.LastActiveTime).ToList();
    }

    private static void Cleanup()
    {
        var cutoff = DateTime.UtcNow.Subtract(BlacklistRetention);
        foreach (var pair in RevokedUsers)
        {
            if (pair.Value < cutoff)
            {
                RevokedUsers.TryRemove(pair.Key, out _);
            }
        }
    }
}
