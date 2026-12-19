using FluentValidation;
using PharmaTrace.Application.Common;

namespace PharmaTrace.Application.Logistics;

public sealed class CreateShipmentRequestValidator : AbstractValidator<CreateShipmentRequest>
{
    public CreateShipmentRequestValidator()
    {
        RuleFor(request => request.FromLocationId).NotEmpty();
        RuleFor(request => request.ToLocationId).NotEmpty()
            .NotEqual(request => request.FromLocationId).WithMessage("Choose another place to send to.");
    }
}

public sealed class ShipmentListRequestValidator : PageRequestValidator<ShipmentListRequest>
{
    public ShipmentListRequestValidator()
    {
        RuleFor(request => request.Status).IsInEnum();
        RuleFor(request => request.Direction).IsInEnum();
    }
}

public sealed class ShipmentUnitListRequestValidator : PageRequestValidator<ShipmentUnitListRequest>;

public sealed class ShipmentExtraListRequestValidator : PageRequestValidator<ShipmentExtraListRequest>;

public sealed class NoticeListRequestValidator : PageRequestValidator<NoticeListRequest>;

public sealed class ShipmentScanRequestValidator : AbstractValidator<ShipmentScanRequest>
{
    public ShipmentScanRequestValidator() => RuleFor(request => request.Code).NotEmpty().MaximumLength(200);
}
