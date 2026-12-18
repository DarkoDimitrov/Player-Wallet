using FluentValidation;
using PlayerWallet.Api.Contracts;

namespace PlayerWallet.Api.Validators;

public sealed class CreateTransactionRequestValidator : AbstractValidator<CreateTransactionRequest>
{
    public const decimal MaxAmount = 1_000_000;

    public CreateTransactionRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .LessThanOrEqualTo(MaxAmount)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true);

        RuleFor(x => x.Type)
            .Must(TransactionTypes.IsValid)
            .WithMessage("Type must be 'credit' or 'debit'.");

        RuleFor(x => x.Reference)
            .MaximumLength(100)
            .Must(reference => !string.IsNullOrWhiteSpace(reference))
            .When(x => x.Reference != null)
            .WithMessage("Reference must not be blank.");
    }
}
