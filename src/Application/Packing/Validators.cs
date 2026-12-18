using FluentValidation;
using PharmaTrace.Application.Common;

namespace PharmaTrace.Application.Packing;

public sealed class OpenCartonRequestValidator : AbstractValidator<OpenCartonRequest>
{
    public OpenCartonRequestValidator() => RuleFor(request => request.LocationId).NotEmpty();
}

public sealed class OpenPalletRequestValidator : AbstractValidator<OpenPalletRequest>
{
    public OpenPalletRequestValidator() => RuleFor(request => request.LocationId).NotEmpty();
}

public sealed class PalletListRequestValidator : PageRequestValidator<PalletListRequest>
{
    public PalletListRequestValidator() => RuleFor(request => request.Status).IsInEnum();
}

public sealed class ScanRequestValidator : AbstractValidator<ScanRequest>
{
    // A DataMatrix of a box has less than 100 characters.
    public ScanRequestValidator() => RuleFor(request => request.Code).NotEmpty().MaximumLength(200);
}

public sealed class CartonListRequestValidator : PageRequestValidator<CartonListRequest>
{
    public CartonListRequestValidator() => RuleFor(request => request.Status).IsInEnum();
}
