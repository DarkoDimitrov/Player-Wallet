using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Contracts;

public sealed record TransactionResponse(
    Guid Id,
    string PlayerId,
    string Type,
    decimal Amount,
    string? Reference,
    DateTimeOffset CreatedAt,
    decimal BalanceAfter)
{
    public static TransactionResponse FromTransaction(Transaction transaction)
    {
        return new TransactionResponse(
            transaction.Id,
            transaction.PlayerId,
            TransactionTypes.ToName(transaction.Type),
            transaction.Amount,
            transaction.Reference,
            transaction.CreatedAt,
            transaction.BalanceAfter);
    }
}

public sealed record CreateTransactionResponse(TransactionResponse Transaction, decimal Balance);

public sealed record BalanceResponse(string PlayerId, decimal Balance);

public sealed record TransactionHistoryResponse(string PlayerId, IReadOnlyList<TransactionResponse> Transactions);
