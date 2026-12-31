using Chet.Admin.Identity.Application.Configuration;
using Chet.Admin.Identity.Application.Services;
using Chet.Admin.Identity.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Identity.UnitTests;

public sealed class PasswordAndCaptchaTests
{
    [Fact]
    public void PasswordServiceHashesAndVerifiesPasswords()
    {
        var service = new PasswordService(Options.Create(new IdentitySecurityOptions()));

        var hash = service.Hash("Secret123");

        Assert.NotEqual("Secret123", hash);
        Assert.True(service.Verify("Secret123", hash));
        Assert.False(service.Verify("Secret124", hash));
        Assert.False(service.Verify("", hash));
    }

    [Fact]
    public void PasswordPolicyValidationRejectsWeakPasswords()
    {
        var options = Options.Create(new IdentitySecurityOptions
        {
            PasswordPolicy = new PasswordPolicyOptions
            {
                MinLength = 8,
                RequireUppercase = true,
                RequireLowercase = true,
                RequireDigit = true,
                RequireSpecialChar = true,
            },
        });
        var service = new PasswordService(options);

        var shortPassword = Assert.Throws<Chet.Admin.BuildingBlocks.Application.BadRequestException>(() => service.Validate("short"));
        Assert.Contains("8", shortPassword.Message, StringComparison.Ordinal);
        Assert.Throws<Chet.Admin.BuildingBlocks.Application.BadRequestException>(() => service.Validate("password"));
        Assert.Throws<Chet.Admin.BuildingBlocks.Application.BadRequestException>(() => service.Validate("password1"));
        Assert.Throws<Chet.Admin.BuildingBlocks.Application.BadRequestException>(() => service.Validate("PASSWORD1!"));
        Assert.Throws<Chet.Admin.BuildingBlocks.Application.BadRequestException>(() => service.Validate("Password!"));
        service.Validate("Password1!");
    }

    [Fact]
    public void PasswordChangeIsRequiredWhenFlaggedOrExpired()
    {
        var options = Options.Create(new IdentitySecurityOptions
        {
            PasswordPolicy = new PasswordPolicyOptions { ExpirationDays = 30 },
        });
        var service = new PasswordService(options);

        Assert.True(service.IsPasswordChangeRequired(new User { MustChangePassword = true }));
        Assert.False(service.IsPasswordChangeRequired(new User()));
        Assert.True(service.IsPasswordChangeRequired(new User { PasswordChangedAt = DateTime.UtcNow.AddDays(-31) }));
        Assert.False(service.IsPasswordChangeRequired(new User { PasswordChangedAt = DateTime.UtcNow.AddDays(-10) }));
    }

    [Fact]
    public void CaptchaIsSingleUseAndCaseInsensitive()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new CaptchaService(cache);

        var (id, code) = service.Generate();
        Assert.Equal(4, code.Length);
        Assert.True(service.Validate(id, code.ToLowerInvariant()));
        Assert.False(service.Validate(id, code));
        Assert.False(service.Validate(null, code));
        Assert.False(service.Validate(id, null));
    }

    [Fact]
    public void CaptchaSvgContainsRenderedCharacters()
    {
        var svg = CaptchaSvg.Render("AB12");

        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains(">A</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">2</text>", svg, StringComparison.Ordinal);
    }
}
