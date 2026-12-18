namespace PlayerWallet.Api.Domain;

public enum TransactionType
{
    Credit,
    Debit
}

public sealed record Transaction(
    Guid Id,
    string PlayerId,
    TransactionType Type,
    decimal Amount,
    string? Reference,
    DateTimeOffset CreatedAt,
    decimal BalanceAfter)
{
    public decimal SignedAmount => Type == TransactionType.Credit ? Amount : -Amount;
}
