using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Services;

public interface IWalletService
{
    Task<CreateTransactionResult> CreateTransactionAsync(
        string playerId, TransactionType type, decimal amount, string? reference, CancellationToken cancellationToken);

    Task<decimal> GetBalanceAsync(string playerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Transaction>> GetTransactionsAsync(string playerId, CancellationToken cancellationToken);

    Task<Transaction?> GetTransactionAsync(string playerId, Guid transactionId, CancellationToken cancellationToken);
}
