using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Configuration;
using Chet.Admin.Identity.Application.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Identity.Application.Services;

public sealed record LoginOutcome(bool Success, string? ErrorMessage, int ErrorStatusCode, LoginResponseDto? Data)
{
    public static LoginOutcome Fail(string message, int statusCode) => new(false, message, statusCode, null);

    public static LoginOutcome Ok(LoginResponseDto data) => new(true, null, 200, data);
}

/// <summary>
/// 认证用例：验证码、登录锁定、令牌签发/刷新、登出与用户信息。
/// </summary>
public sealed class AuthService
{
    private readonly IIdentityDbContext _dbContext;
    private readonly IPasswordService _passwordService;
    private readonly ITokenService _tokenService;
    private readonly CaptchaService _captchaService;
    private readonly OnlineUserService _onlineUserService;
    private readonly IAuthorizationDirectoryClient _authorizationClient;
    private readonly IEventOutbox _outbox;
    private readonly IdentitySecurityOptions _securityOptions;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IIdentityDbContext dbContext,
        IPasswordService passwordService,
        ITokenService tokenService,
        CaptchaService captchaService,
        OnlineUserService onlineUserService,
        IAuthorizationDirectoryClient authorizationClient,
        IEventOutbox outbox,
        IOptions<IdentitySecurityOptions> securityOptions,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _passwordService = passwordService;
        _tokenService = tokenService;
        _captchaService = captchaService;
        _onlineUserService = onlineUserService;
        _authorizationClient = authorizationClient;
        _outbox = outbox;
        _securityOptions = securityOptions.Value;
        _logger = logger;
    }

    public async Task<LoginOutcome> LoginAsync(LoginDto dto, string clientIp, string userAgent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var lockout = _securityOptions.LoginLockout ?? new LoginLockoutOptions();
        var maxFailCount = Math.Max(1, lockout.MaxFailCount);
        var lockMinutes = Math.Max(1, lockout.LockMinutes);

        if (_securityOptions.Captcha?.Enabled == true
            && !_captchaService.Validate(dto.CaptchaId, dto.CaptchaCode))
        {
            return LoginOutcome.Fail("验证码错误或已过期", 400);
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false);
        if (user != null && user.LockedUntil.HasValue)
        {
            if (user.LockedUntil.Value > DateTime.UtcNow)
            {
                return LoginOutcome.Fail("邮箱或密码错误", 400);
            }

            user.LoginFailCount = 0;
            user.LockedUntil = null;
        }

        if (user is null || !_passwordService.Verify(dto.Password, user.PasswordHash))
        {
            var accountLocked = false;
            if (user != null)
            {
                user.LoginFailCount++;
                if (user.LoginFailCount >= maxFailCount)
                {
                    user.LockedUntil = DateTime.UtcNow.AddMinutes(lockMinutes);
                    accountLocked = true;
                    _logger.LogWarning("Account locked for user {Email} until {LockedUntil}.", user.Email, user.LockedUntil);
                }

                user.UpdatedAt = DateTime.UtcNow;
            }

            await _outbox.EnqueueAsync(new AuditLogRecordedIntegrationEvent
            {
                UserId = user?.Id ?? 0,
                UserName = user?.Name ?? dto.Email,
                Action = "LoginFailed",
                Module = "Auth",
                Description = accountLocked ? "登录失败，账号已锁定" : "登录失败",
                HttpMethod = "POST",
                RequestPath = "/api/v1/auth/login",
                StatusCode = 401,
                ClientIp = clientIp,
                UserAgent = userAgent,
                OperatedAt = DateTime.UtcNow,
            }, cancellationToken).ConfigureAwait(false);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return LoginOutcome.Fail("邮箱或密码错误", 400);
        }

        user.LoginFailCount = 0;
        user.LockedUntil = null;
        if (!user.PasswordChangedAt.HasValue)
        {
            user.PasswordChangedAt = user.UpdatedAt != default ? user.UpdatedAt : user.CreatedAt;
        }

        var mustChangePassword = _passwordService.IsPasswordChangeRequired(user);
        var access = await _authorizationClient.GetUserAccessAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var accessToken = _tokenService.CreateAccessToken(user, access, mustChangePassword);
        var refreshToken = _tokenService.GenerateRefreshToken();
        user.RefreshToken = _tokenService.HashRefreshToken(refreshToken);
        user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(_tokenService.RefreshTokenDays > 0 ? _tokenService.RefreshTokenDays : 7);

        await _outbox.EnqueueAsync(new AuditLogRecordedIntegrationEvent
        {
            UserId = user.Id,
            UserName = user.Name,
            Action = "Login",
            Module = "Auth",
            Description = "用户登录",
            HttpMethod = "POST",
            RequestPath = "/api/v1/auth/login",
            StatusCode = 200,
            ClientIp = clientIp,
            UserAgent = userAgent,
            OperatedAt = DateTime.UtcNow,
        }, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _onlineUserService.UserOnline(user.Id, user.Name, clientIp);
        _logger.LogInformation("User {UserId} logged in.", user.Id);

        return LoginOutcome.Ok(new LoginResponseDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            RequireCaptcha = _securityOptions.Captcha?.Enabled == true,
            MustChangePassword = mustChangePassword,
        });
    }

    public async Task<JwtTokenDto> RefreshTokenAsync(RefreshTokenDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (string.IsNullOrWhiteSpace(dto.AccessToken) || string.IsNullOrWhiteSpace(dto.RefreshToken))
        {
            throw new UnauthorizedAccessException("Invalid token");
        }

        int? userId;
        try
        {
            userId = _tokenService.GetUserIdFromExpiredToken(dto.AccessToken);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new UnauthorizedAccessException("Invalid access token");
        }

        if (userId is null or <= 0)
        {
            throw new UnauthorizedAccessException("Invalid access token");
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken).ConfigureAwait(false)
            ?? throw new UnauthorizedAccessException("User not found");
        if (string.IsNullOrEmpty(user.RefreshToken) || !string.Equals(user.RefreshToken, _tokenService.HashRefreshToken(dto.RefreshToken), StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Invalid refresh token");
        }

        if (user.RefreshTokenExpiryTime < DateTime.UtcNow)
        {
            throw new UnauthorizedAccessException("Refresh token expired");
        }

        var mustChangePassword = _passwordService.IsPasswordChangeRequired(user);
        var access = await _authorizationClient.GetUserAccessAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var newAccessToken = _tokenService.CreateAccessToken(user, access, mustChangePassword);
        var newRefreshToken = _tokenService.GenerateRefreshToken();
        user.RefreshToken = _tokenService.HashRefreshToken(newRefreshToken);
        user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(_tokenService.RefreshTokenDays > 0 ? _tokenService.RefreshTokenDays : 7);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new JwtTokenDto { AccessToken = newAccessToken, RefreshToken = newRefreshToken };
    }

    public async Task LogoutAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        if (user != null)
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            user.TokenVersion++;
            user.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        _onlineUserService.UserOffline(userId);
    }

    public async Task<UserInfoDto> GetUserInfoAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false)
            ?? throw new UnauthorizedAccessException("User not found");
        var access = await _authorizationClient.GetUserAccessAsync(userId, cancellationToken).ConfigureAwait(false);
        return new UserInfoDto
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            DepartmentId = user.DepartmentId,
            Avatar = user.Avatar,
            Roles = access.Roles.ToList(),
            Permissions = access.Permissions.ToList(),
        };
    }
}
