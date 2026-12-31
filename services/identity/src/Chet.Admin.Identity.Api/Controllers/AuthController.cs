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

    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult GetCaptcha()
    {
        var (id, code) = _captchaService.Generate();
        return Ok(ApiResponse.Ok(new CaptchaDto { Id = id, Svg = CaptchaSvg.Render(code) }, "Captcha generated successfully"));
    }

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

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto refreshTokenDto, CancellationToken cancellationToken)
    {
        var token = await _authService.RefreshTokenAsync(refreshTokenDto, cancellationToken);
        return Ok(ApiResponse.Ok(token, "Token refreshed successfully"));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _authService.LogoutAsync(GetUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(null, "Logout successful"));
    }

    [HttpGet("user-info")]
    [Authorize]
    public async Task<IActionResult> GetUserInfo(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _authService.GetUserInfoAsync(GetUserId(), cancellationToken), "User info retrieved successfully"));

    [HttpGet("codes")]
    [Authorize]
    public async Task<IActionResult> GetAccessCodes(CancellationToken cancellationToken)
    {
        var info = await _authService.GetUserInfoAsync(GetUserId(), cancellationToken);
        return Ok(ApiResponse.Ok(info.Permissions, "Access codes retrieved successfully"));
    }

    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetByIdAsync(GetUserId(), cancellationToken), "Profile retrieved successfully"));

    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto, CancellationToken cancellationToken)
    {
        await _userService.UpdateProfileAsync(GetUserId(), dto.Name, dto.Avatar, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Profile updated successfully"));
    }

    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto, CancellationToken cancellationToken)
    {
        await _userService.ChangePasswordAsync(GetUserId(), dto.OldPassword, dto.NewPassword, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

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
