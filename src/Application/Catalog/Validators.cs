using FluentValidation;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Catalog;

namespace PharmaTrace.Application.Catalog;

public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(request => request.Gtin).Must(gtin => Gtin.Normalize(gtin) is not null)
            .WithMessage("The GTIN is not correct. It needs 13 or 14 digits, and the last digit must match the others.");
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Product.MaximumNameLength);
        RuleFor(request => request.BoxesPerCarton).Must(Product.IsValidBoxesPerCarton)
            .WithMessage($"A carton has 1 to {Product.MaximumBoxesPerCarton:N0} boxes.");
    }
}

public abstract class BatchDetailsValidator<T> : AbstractValidator<T>
    where T : IBatchDetailsRequest
{
    protected BatchDetailsValidator(TimeProvider time)
    {
        RuleFor(request => request.BatchNumber).Must(Batch.IsValidNumber)
            .WithMessage("Use 1 to 20 letters, digits or the signs - _ / . in the batch number.");
        RuleFor(request => request.ExpiryDate).Must(date => date > time.Today())
            .WithMessage("The expiry date must be after today.");
        RuleFor(request => request.PlannedQuantity).InclusiveBetween(1, Batch.MaximumQuantity)
            .WithMessage($"A batch has 1 to {Batch.MaximumQuantity:N0} boxes.");
    }
}

public sealed class CreateBatchRequestValidator : BatchDetailsValidator<CreateBatchRequest>
{
    public CreateBatchRequestValidator(TimeProvider time)
        : base(time) => RuleFor(request => request.ProductId).NotEmpty();
}

public sealed class ChangeBatchRequestValidator(TimeProvider time) : BatchDetailsValidator<ChangeBatchRequest>(time);

public sealed class ProductListRequestValidator : PageRequestValidator<ProductListRequest>
{
    public ProductListRequestValidator() => RuleFor(request => request.Search).MaximumLength(200);
}

public sealed class BatchListRequestValidator : PageRequestValidator<BatchListRequest>
{
    public BatchListRequestValidator()
    {
        RuleFor(request => request.Status).IsInEnum();
        RuleFor(request => request.Sort).IsInEnum();
    }
}
