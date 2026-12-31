using Chet.Admin.Notification.Application.Contracts;
using FluentValidation;

namespace Chet.Admin.Notification.Application.Validators;

public sealed class CreateNotificationDtoValidator : AbstractValidator<CreateNotificationDto>
{
    public CreateNotificationDtoValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Type).MaximumLength(50).When(x => !string.IsNullOrWhiteSpace(x.Type));
        RuleFor(x => x.Priority).MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.Priority));
    }
}
