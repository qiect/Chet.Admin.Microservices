using Chet.Admin.Identity.Application.Contracts;
using Chet.Admin.Identity.Application.Validators;
using Chet.Admin.Identity.Domain;

namespace Chet.Admin.Identity.UnitTests;

public sealed class UserTests
{
    [Fact]
    public void NewUserStartsWithSafeDefaults()
    {
        var user = new User();

        Assert.Equal(0, user.TokenVersion);
        Assert.Equal(0, user.LoginFailCount);
        Assert.False(user.MustChangePassword);
        Assert.Null(user.LockedUntil);
        Assert.Null(user.RefreshToken);
        Assert.Null(user.DepartmentId);
        Assert.NotEqual(default, user.CreatedAt);
    }

    [Fact]
    public void AssignIdSetsIdentifier()
    {
        var user = new User();

        user.AssignId(9);

        Assert.Equal(9, user.Id);
    }

    [Fact]
    public void LoginValidatorRejectsInvalidInput()
    {
        var validator = new LoginDtoValidator();

        var result = validator.Validate(new LoginDto { Email = "not-an-email", Password = string.Empty });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginDto.Email));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginDto.Password));
        Assert.True(validator.Validate(new LoginDto { Email = "a@b.com", Password = "secret" }).IsValid);
    }

    [Fact]
    public void UserCreateValidatorRejectsInvalidInput()
    {
        var validator = new UserCreateDtoValidator();

        var result = validator.Validate(new UserCreateDto
        {
            Name = string.Empty,
            Email = "bad-email",
            Password = "123",
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UserCreateDto.Name));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UserCreateDto.Email));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UserCreateDto.Password));
    }
}
