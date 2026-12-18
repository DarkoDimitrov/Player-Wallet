using PlayerWallet.Api.Domain;
using PlayerWallet.Api.Repositories;

namespace PlayerWallet.Tests.Unit;

public class InMemoryWalletRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly InMemoryWalletRepository _repository = new();

    [Fact]
    public async Task SaveThenFind_ReturnsSavedWallet()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 10m, null, Now);

        await _repository.SaveAsync(wallet, default);
        var loaded = await _repository.FindAsync("p1", default);

        Assert.Equal(10m, loaded!.Balance);
        Assert.Equal(1, loaded.Version);
    }

    [Fact]
    public async Task Find_ReturnsACopy_UnsavedChangesDoNotLeak()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 10m, null, Now);
        await _repository.SaveAsync(wallet, default);

        var copy = await _repository.FindAsync("p1", default);
        copy!.Apply(TransactionType.Credit, 999m, null, Now);

        Assert.Equal(10m, (await _repository.FindAsync("p1", default))!.Balance);
    }

    [Fact]
    public async Task Save_WithOutdatedVersion_ThrowsConflict()
    {
        var initial = Wallet.Open("p1");
        initial.Apply(TransactionType.Credit, 100m, null, Now);
        await _repository.SaveAsync(initial, default);

        var first = await _repository.FindAsync("p1", default);
        var second = await _repository.FindAsync("p1", default);
        first!.Apply(TransactionType.Debit, 100m, null, Now);
        second!.Apply(TransactionType.Debit, 100m, null, Now);

        await _repository.SaveAsync(first, default);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _repository.SaveAsync(second, default));
        Assert.Equal(0m, (await _repository.FindAsync("p1", default))!.Balance);
    }
}
