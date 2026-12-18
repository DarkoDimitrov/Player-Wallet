using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Repositories;

public interface IWalletRepository
{
    Task<Wallet?> FindAsync(string playerId, CancellationToken cancellationToken);
    Task SaveAsync(Wallet wallet, CancellationToken cancellationToken);
}
