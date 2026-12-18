using PlayerWallet.Api.Domain;
using PlayerWallet.Api.Repositories;

namespace PlayerWallet.Api.Services;

public sealed class WalletService : IWalletService
{
    private const int MaxAttempts = 5;

    private readonly IWalletRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<WalletService> _logger;

    public WalletService(IWalletRepository repository, TimeProvider timeProvider, ILogger<WalletService> logger)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreateTransactionResult> CreateTransactionAsync(
        string playerId, TransactionType type, decimal amount, string? reference, CancellationToken cancellationToken)
    {
        var attempt = 1;
        while (true)
        {
            try
            {
                return await TryCreateTransactionAsync(playerId, type, amount, reference, cancellationToken);
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {

                _logger.LogDebug("Concurrency conflict for player {PlayerId} on attempt {Attempt}", playerId, attempt);
                attempt++;
            }
        }
    }

    public async Task<decimal> GetBalanceAsync(string playerId, CancellationToken cancellationToken)
    {
        var wallet = await _repository.FindAsync(playerId, cancellationToken);
        return wallet?.Balance ?? 0;
    }

    public async Task<IReadOnlyList<Transaction>> GetTransactionsAsync(string playerId, CancellationToken cancellationToken)
    {
        var wallet = await _repository.FindAsync(playerId, cancellationToken);
        if (wallet == null)
        {
            return Array.Empty<Transaction>();
        }

        return wallet.Transactions.Reverse().ToList();
    }

    public async Task<Transaction?> GetTransactionAsync(string playerId, Guid transactionId, CancellationToken cancellationToken)
    {
        var wallet = await _repository.FindAsync(playerId, cancellationToken);
        return wallet?.Transactions.FirstOrDefault(t => t.Id == transactionId);
    }

    private async Task<CreateTransactionResult> TryCreateTransactionAsync(
        string playerId, TransactionType type, decimal amount, string? reference, CancellationToken cancellationToken)
    {
        var wallet = await _repository.FindAsync(playerId, cancellationToken) ?? Wallet.Open(playerId);

        if (reference != null)
        {
            var existing = wallet.FindByReference(reference);
            if (existing != null)
            {
                return ReplayOrReject(existing, type, amount);
            }
        }

        var transaction = wallet.Apply(type, amount, reference, _timeProvider.GetUtcNow());
        await _repository.SaveAsync(wallet, cancellationToken);

        _logger.LogInformation("Created {Type} of {Amount} for player {PlayerId}, new balance {Balance}",
            type, amount, playerId, wallet.Balance);

        return new CreateTransactionResult(transaction, wallet.Balance, IsReplay: false);
    }

    private CreateTransactionResult ReplayOrReject(Transaction existing, TransactionType type, decimal amount)
    {
        if (existing.Type != type || existing.Amount != amount)
        {
            throw new DuplicateReferenceException(existing.PlayerId, existing.Reference!);
        }

        _logger.LogInformation("Returning existing transaction {TransactionId} for reference {Reference}",
            existing.Id, existing.Reference);

        return new CreateTransactionResult(existing, existing.BalanceAfter, IsReplay: true);
    }
}
