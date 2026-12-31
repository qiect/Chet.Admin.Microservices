using System.Collections.Concurrent;
using Chet.Admin.Identity.Application.Configuration;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Identity.Application.Services;

/// <summary>
/// 按 IP 统计登录失败并实施临时封禁（单实例内存实现，重启即重置）。
/// 与账号维度锁定互补：账号锁定防止密码爆破，IP 封禁防止攻击者恶意锁死任意已知账号（账号锁定 DoS）。
/// </summary>
public sealed class LoginThrottleService
{
    private sealed record Attempt(int Count, DateTime WindowStart, DateTime? LockedUntil);

    private readonly ConcurrentDictionary<string, Attempt> _attempts = new();
    private readonly IdentitySecurityOptions _options;

    public LoginThrottleService(IOptions<IdentitySecurityOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>当前 IP 是否已被封禁。</summary>
    public bool IsBlocked(string clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp) || !_attempts.TryGetValue(clientIp, out var attempt))
        {
            return false;
        }

        if (attempt.LockedUntil is { } lockedUntil)
        {
            if (lockedUntil > DateTime.UtcNow)
            {
                return true;
            }

            _attempts.TryRemove(clientIp, out _);
        }

        return false;
    }

    /// <summary>记录一次登录失败；窗口内失败达到阈值时封禁该 IP。</summary>
    public void RecordFailure(string clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp))
        {
            return;
        }

        var policy = _options.LoginLockout ?? new LoginLockoutOptions();
        var window = TimeSpan.FromMinutes(Math.Max(1, policy.IpWindowMinutes));
        var lockDuration = TimeSpan.FromMinutes(Math.Max(1, policy.IpLockMinutes));
        var maxFailures = Math.Max(3, policy.MaxFailCountPerIp);
        var now = DateTime.UtcNow;

        _attempts.AddOrUpdate(
            clientIp,
            _ => new Attempt(1, now, null),
            (_, attempt) =>
            {
                if (attempt.LockedUntil is { } lockedUntil && lockedUntil > now)
                {
                    return attempt;
                }

                var expired = now - attempt.WindowStart > window;
                var start = expired ? now : attempt.WindowStart;
                var count = expired ? 1 : attempt.Count + 1;
                return count >= maxFailures ? new Attempt(count, start, now.Add(lockDuration)) : new Attempt(count, start, null);
            });
    }

    /// <summary>登录成功后清空该 IP 的失败计数。</summary>
    public void RecordSuccess(string clientIp)
    {
        if (!string.IsNullOrWhiteSpace(clientIp))
        {
            _attempts.TryRemove(clientIp, out _);
        }
    }
}
