using Chet.Admin.Authorization.Application.Contracts;
using FluentValidation;

namespace Chet.Admin.Authorization.Application.Validators;

public sealed class RoleCreateDtoValidator : AbstractValidator<RoleCreateDto>
{
    public RoleCreateDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class RoleUpdateDtoValidator : AbstractValidator<RoleUpdateDto>
{
    public RoleUpdateDtoValidator()
    {
        RuleFor(x => x.Code).MaximumLength(50).When(x => x.Code != null);
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
        RuleFor(x => x.DataScope).Must(scope => scope is "All" or "Self" or "Dept" or "DeptAndChild" or "Custom")
            .When(x => x.DataScope != null).WithMessage("无效的数据权限范围");
    }
}

public sealed class UpdateDataScopeDtoValidator : AbstractValidator<UpdateDataScopeDto>
{
    public UpdateDataScopeDtoValidator()
    {
        RuleFor(x => x.DataScope).NotEmpty()
            .Must(scope => scope is "All" or "Self" or "Dept" or "DeptAndChild" or "Custom")
            .WithMessage("无效的数据权限范围");
        RuleFor(x => x.CustomDeptIds).NotEmpty().When(x => x.DataScope == "Custom").WithMessage("自定义数据权限必须至少指定一个部门");
    }
}

public sealed class MenuCreateDtoValidator : AbstractValidator<MenuCreateDto>
{
    public MenuCreateDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Path).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}

public sealed class MenuUpdateDtoValidator : AbstractValidator<MenuUpdateDto>
{
    public MenuUpdateDtoValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Path).MaximumLength(255).When(x => x.Path != null);
        RuleFor(x => x.Type).MaximumLength(20).When(x => x.Type != null);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}
