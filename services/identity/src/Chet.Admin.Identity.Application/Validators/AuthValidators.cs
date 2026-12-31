using Chet.Admin.Identity.Application.Contracts;
using FluentValidation;

namespace Chet.Admin.Identity.Application.Validators;

public sealed class LoginDtoValidator : AbstractValidator<LoginDto>
{
    public LoginDtoValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("邮箱不能为空").EmailAddress().WithMessage("请输入有效的邮箱地址");
        RuleFor(x => x.Password).NotEmpty().WithMessage("密码不能为空");
    }
}

public sealed class UserCreateDtoValidator : AbstractValidator<UserCreateDto>
{
    public UserCreateDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("用户名不能为空").MaximumLength(100).WithMessage("用户名长度不能超过100个字符");
        RuleFor(x => x.Email).NotEmpty().WithMessage("邮箱不能为空").EmailAddress().WithMessage("请输入有效的邮箱地址")
            .MaximumLength(255).WithMessage("邮箱长度不能超过255个字符");
        RuleFor(x => x.Password).NotEmpty().WithMessage("密码不能为空").MinimumLength(6).WithMessage("密码长度不能少于6个字符");
    }
}

public sealed class UserUpdateDtoValidator : AbstractValidator<UserUpdateDto>
{
    public UserUpdateDtoValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100).WithMessage("用户名长度不能超过100个字符").When(x => !string.IsNullOrWhiteSpace(x.Name));
        RuleFor(x => x.Email).EmailAddress().WithMessage("请输入有效的邮箱地址")
            .MaximumLength(255).WithMessage("邮箱长度不能超过255个字符").When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Password).MinimumLength(6).WithMessage("密码至少6位").When(x => !string.IsNullOrWhiteSpace(x.Password));
    }
}
