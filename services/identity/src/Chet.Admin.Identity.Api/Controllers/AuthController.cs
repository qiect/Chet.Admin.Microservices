using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Identity.Application.Contracts;
using Chet.Admin.Identity.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Identity.Api.Controllers;

/// <summary>
/// 身份认证与个人中心接口：验证码、登录、刷新令牌、登出、用户信息、权限码与密码管理。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly UserService _userService;
    private readonly CaptchaService _captchaService;

    public AuthController(AuthService authService, UserService userService, CaptchaService captchaService)
    {
        _authService = authService;
        _userService = userService;
        _captchaService = captchaService;
    }

    /// <summary>
    /// 获取图形验证码。
    /// </summary>
    /// <remarks>返回一次性验证码 ID 与内嵌 PNG 位图的 SVG data-URI，有效期 5 分钟。</remarks>
    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult GetCaptcha()
    {
        var (id, code) = _captchaService.Generate();
        return Ok(ApiResponse.Ok(new CaptchaDto { Id = id, Svg = CaptchaSvg.Render(code) }, "Captcha generated successfully"));
    }

    /// <summary>
    /// 账号密码登录。
    /// </summary>
    /// <remarks>验证码开启时必须提供 captchaId 与 captchaCode；失败返回 HTTP 200 且 success=false，同一 IP 频繁失败返回 statusCode=429。</remarks>
    /// <param name="loginDto">登录凭据。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginDto loginDto, CancellationToken cancellationToken)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var userAgent = Request.Headers.UserAgent.ToString();
        var outcome = await _authService.LoginAsync(loginDto, clientIp, userAgent, cancellationToken);
        return Ok(outcome.Success
            ? ApiResponse.Ok(outcome.Data, "Login successful")
            : ApiResponse.Error(outcome.ErrorMessage, outcome.ErrorStatusCode));
    }

    /// <summary>
    /// 刷新访问令牌。
    /// </summary>
    /// <remarks>使用刷新令牌换取新的访问令牌与刷新令牌，旧刷新令牌立即失效。</remarks>
    /// <param name="refreshTokenDto">访问令牌与刷新令牌。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto refreshTokenDto, CancellationToken cancellationToken)
    {
        var token = await _authService.RefreshTokenAsync(refreshTokenDto, cancellationToken);
        return Ok(ApiResponse.Ok(token, "Token refreshed successfully"));
    }

    /// <summary>
    /// 退出登录。
    /// </summary>
    /// <remarks>清空刷新令牌并递增 token_version，使当前用户已有访问令牌失效。</remarks>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _authService.LogoutAsync(GetUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "Logout successful"));
    }

    /// <summary>
    /// 获取当前登录用户信息。
    /// </summary>
    /// <remarks>返回用户基础信息、角色编码与权限码集合。</remarks>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("user-info")]
    [Authorize]
    public async Task<IActionResult> GetUserInfo(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _authService.GetUserInfoAsync(GetUserId(), cancellationToken), "User info retrieved successfully"));

    /// <summary>
    /// 获取当前用户权限码。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("codes")]
    [Authorize]
    public async Task<IActionResult> GetAccessCodes(CancellationToken cancellationToken)
    {
        var info = await _authService.GetUserInfoAsync(GetUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(info.Permissions, "Access codes retrieved successfully"));
    }

    /// <summary>
    /// 获取个人资料。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetByIdAsync(GetUserId(), cancellationToken), "Profile retrieved successfully"));

    /// <summary>
    /// 更新个人资料。
    /// </summary>
    /// <param name="dto">可更新的姓名与头像。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto, CancellationToken cancellationToken)
    {
        await _userService.UpdateProfileAsync(GetUserId(), dto.Name, dto.Avatar, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Profile updated successfully"));
    }

    /// <summary>
    /// 修改密码。
    /// </summary>
    /// <remarks>修改成功后递增 token_version，原访问令牌失效。</remarks>
    /// <param name="dto">原密码与新密码。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto, CancellationToken cancellationToken)
    {
        await _userService.ChangePasswordAsync(GetUserId(), dto.OldPassword, dto.NewPassword, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

    /// <summary>
    /// 强制修改密码。
    /// </summary>
    /// <remarks>用于首次登录或密码过期后的强制改密流程，成功后清除强制改密标记。</remarks>
    /// <param name="dto">原密码与新密码。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("force-change-password")]
    [Authorize]
    public async Task<IActionResult> ForceChangePassword([FromBody] ForceChangePasswordDto dto, CancellationToken cancellationToken)
    {
        await _userService.ChangePasswordAsync(GetUserId(), dto.OldPassword, dto.NewPassword, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

    private int GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub);
        if (claim == null || !int.TryParse(claim.Value, out var userId))
        {
            throw new UnauthorizedAccessException();
        }

        return userId;
    }
}
