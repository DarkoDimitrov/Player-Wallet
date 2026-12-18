using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PlayerWallet.Api.Domain;
using PlayerWallet.Api.Repositories;
using PlayerWallet.Api.Services;

namespace PlayerWallet.Tests.Unit;

public class WalletServiceTests
{
    private const string Player = "p1";
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryWalletRepository _repository = new();

    private WalletService CreateService(IWalletRepository? repository = null) =>
        new(repository ?? _repository, _time, NullLogger<WalletService>.Instance);

    private static Task<CreateTransactionResult> Credit(WalletService s, decimal amount, string? reference = null) =>
        s.CreateTransactionAsync(Player, TransactionType.Credit, amount, reference, default);

    private static Task<CreateTransactionResult> Debit(WalletService s, decimal amount, string? reference = null) =>
        s.CreateTransactionAsync(Player, TransactionType.Debit, amount, reference, default);

    [Fact]
    public async Task FirstCredit_CreatesWallet_AndReturnsNewBalance()
    {
        var service = CreateService();

        var result = await Credit(service, 50m, "WELCOME_BONUS_001");

        Assert.False(result.IsReplay);
        Assert.Equal(50m, result.Balance);
        Assert.Equal(_time.GetUtcNow(), result.Transaction.CreatedAt);
        Assert.Equal(50m, await service.GetBalanceAsync(Player, default));
    }

    [Fact]
    public async Task Balance_CountsOnlyConfirmedTransactions()
    {
        var service = CreateService();

        await Credit(service, 100m);
        await Debit(service, 30m);
        await Assert.ThrowsAsync<InsufficientFundsException>(() => Debit(service, 500m)); // rejected, not counted

        Assert.Equal(70m, await service.GetBalanceAsync(Player, default));
        Assert.Equal(2, (await service.GetTransactionsAsync(Player, default)).Count);
    }

    [Fact]
    public async Task SameReferenceAndPayload_ReturnsOriginal_WithoutCreditingTwice()
    {
        var service = CreateService();
        var first = await Credit(service, 50m, "REF-1");

        var replay = await Credit(service, 50m, "REF-1");

        Assert.True(replay.IsReplay);
        Assert.Equal(first.Transaction.Id, replay.Transaction.Id);
        Assert.Equal(50m, await service.GetBalanceAsync(Player, default));
    }

    [Fact]
    public async Task SameReferenceDifferentPayload_IsRejected()
    {
        var service = CreateService();
        await Credit(service, 50m, "REF-1");

        await Assert.ThrowsAsync<DuplicateReferenceException>(() => Credit(service, 60m, "REF-1"));
    }

    [Fact]
    public async Task History_IsNewestFirst()
    {
        var service = CreateService();
        await Credit(service, 1m, "A");
        _time.Advance(TimeSpan.FromSeconds(1));
        await Credit(service, 2m, "B");
        _time.Advance(TimeSpan.FromSeconds(1));
        await Debit(service, 3m, "C");

        var history = await service.GetTransactionsAsync(Player, default);

        Assert.Equal(new[] { "C", "B", "A" }, history.Select(t => t.Reference));
    }

    [Fact]
    public async Task UnknownPlayer_HasZeroBalance_AndEmptyHistory()
    {
        var service = CreateService();

        Assert.Equal(0m, await service.GetBalanceAsync("nobody", default));
        Assert.Empty(await service.GetTransactionsAsync("nobody", default));
    }

    [Fact]
    public async Task Conflict_IsRetried_AndRecheckedAgainstLatestBalance()
    {
        // Another request spends the whole balance between our load and save,
        // so on retry our debit must be rejected.
        await Credit(CreateService(), 100m);
        var racing = new RacingRepository(_repository, () => Debit(CreateService(), 100m));

        await Assert.ThrowsAsync<InsufficientFundsException>(() => Debit(CreateService(racing), 60m));
        Assert.Equal(0m, await CreateService().GetBalanceAsync(Player, default));
    }

    [Fact]
    public async Task ParallelDebits_NeverOverdraw()
    {
        // Some requests may run out of retries and fail with a conflict; the balance must still be correct.
        var service = CreateService();
        await Credit(service, 100m);

        var tasks = Enumerable.Range(0, 50).Select(_ => Task.Run(async () =>
        {
            try
            {
                await Debit(service, 10m);
                return true;
            }
            catch (Exception e) when (e is InsufficientFundsException or ConcurrencyConflictException)
            {
                return false;
            }
        }));
        var succeeded = (await Task.WhenAll(tasks)).Count(ok => ok);

        var balance = await service.GetBalanceAsync(Player, default);
        Assert.True(balance >= 0);
        Assert.Equal(100m - succeeded * 10m, balance);
    }

    // Simulates another request saving the wallet between our load and our save.
    private sealed class RacingRepository : IWalletRepository
    {
        private readonly IWalletRepository _inner;
        private readonly Func<Task> _competingWrite;
        private bool _raced;

        public RacingRepository(IWalletRepository inner, Func<Task> competingWrite)
        {
            _inner = inner;
            _competingWrite = competingWrite;
        }

        public Task<Wallet?> FindAsync(string playerId, CancellationToken ct) => _inner.FindAsync(playerId, ct);

        public async Task SaveAsync(Wallet wallet, CancellationToken ct)
        {
            if (!_raced)
            {
                _raced = true;
                await _competingWrite();
            }

            await _inner.SaveAsync(wallet, ct);
        }
    }
}
