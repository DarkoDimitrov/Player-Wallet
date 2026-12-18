using System.Collections.Concurrent;
using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Repositories;

public sealed class InMemoryWalletRepository : IWalletRepository
{
    private readonly ConcurrentDictionary<string, StoredWallet> _wallets = new();

    public Task<Wallet?> FindAsync(string playerId, CancellationToken cancellationToken)
    {
        Wallet? wallet = null;

        if (_wallets.TryGetValue(playerId, out var stored))
        {
            wallet = Wallet.Restore(playerId, stored.Transactions, stored.Version);
        }

        return Task.FromResult(wallet);
    }

    public Task SaveAsync(Wallet wallet, CancellationToken cancellationToken)
    {
        var updated = new StoredWallet(wallet.Transactions.ToArray(), wallet.Version + 1);

        bool saved;
        if (wallet.Version == 0)
        {
            saved = _wallets.TryAdd(wallet.PlayerId, updated);
        }
        else
        {
            // Optimistic concurrency: TryUpdate only replaces the value if it is still the exact
            // snapshot we checked, so two requests can't both save on top of the same version.
            saved = _wallets.TryGetValue(wallet.PlayerId, out var current)
                && current.Version == wallet.Version
                && _wallets.TryUpdate(wallet.PlayerId, updated, current);
        }

        if (!saved)
        {
            throw new ConcurrencyConflictException(wallet.PlayerId);
        }

        return Task.CompletedTask;
    }

    private sealed class StoredWallet
    {
        public StoredWallet(Transaction[] transactions, long version)
        {
            Transactions = transactions;
            Version = version;
        }

        public Transaction[] Transactions { get; }

        public long Version { get; }
    }
}
