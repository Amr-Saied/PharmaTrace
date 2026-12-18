using FluentValidation;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Identity;

namespace PharmaTrace.Application.Identity;

internal static class IdentityRules
{
    // The limit stops very long passwords, which are slow to check.
    public const int MaximumPasswordLength = 128;
    public const int MinimumPasswordLength = 12;

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().EmailAddress().MaximumLength(256);

    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(200);
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).ValidEmail();
        RuleFor(request => request.Password).NotEmpty().MaximumLength(IdentityRules.MaximumPasswordLength);
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword).NotEmpty().MaximumLength(IdentityRules.MaximumPasswordLength);
        RuleFor(request => request.NewPassword)
            .NotEmpty()
            .MinimumLength(IdentityRules.MinimumPasswordLength)
            .MaximumLength(IdentityRules.MaximumPasswordLength)
            .NotEqual(request => request.CurrentPassword)
            .WithMessage("The new password must be different from the current one.");
    }
}

public sealed class CreateCompanyRequestValidator : AbstractValidator<CreateCompanyRequest>
{
    public CreateCompanyRequestValidator()
    {
        RuleFor(request => request.Name).ValidName();
        RuleFor(request => request.Type).IsInEnum();
    }
}

public sealed class SetGs1PrefixRequestValidator : AbstractValidator<SetGs1PrefixRequest>
{
    public SetGs1PrefixRequestValidator() =>
        RuleFor(request => request.Gs1Prefix).Must(Company.IsValidGs1Prefix)
            .WithMessage("A GS1 prefix has 7 to 10 digits.");
}

public sealed class CreateLocationRequestValidator : AbstractValidator<CreateLocationRequest>
{
    public CreateLocationRequestValidator()
    {
        RuleFor(request => request.CompanyId).NotEmpty();
        RuleFor(request => request.Gln).Must(Gln.IsValid)
            .WithMessage("The GLN is not correct. It needs 13 digits, and the last digit must match the others.");
        RuleFor(request => request.Name).ValidName();
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.CompanyId).NotEmpty();
        RuleFor(request => request.Email).ValidEmail();
    }
}

public sealed class CompanyListRequestValidator : PageRequestValidator<CompanyListRequest>
{
    public CompanyListRequestValidator() => RuleFor(request => request.Search).MaximumLength(200);
}

public sealed class LocationListRequestValidator : PageRequestValidator<LocationListRequest>;

public sealed class UserListRequestValidator : PageRequestValidator<UserListRequest>;

public sealed class DestinationListRequestValidator : PageRequestValidator<DestinationListRequest>
{
    public DestinationListRequestValidator() => RuleFor(request => request.Search).MaximumLength(200);
}
