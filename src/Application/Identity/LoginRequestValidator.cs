using FluentValidation;

namespace PharmaTrace.Application.Identity;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(256);

        // The limit stops very long passwords, which are slow to check.
        RuleFor(request => request.Password).NotEmpty().MaximumLength(128);
    }
}
