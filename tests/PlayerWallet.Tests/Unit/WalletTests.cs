using PlayerWallet.Api.Domain;

namespace PlayerWallet.Tests.Unit;

public class WalletTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Credit_IncreasesBalance()
    {
        var wallet = Wallet.Open("p1");

        var tx = wallet.Apply(TransactionType.Credit, 50m, "BONUS_1", Now);

        Assert.Equal(50m, wallet.Balance);
        Assert.Equal(50m, tx.BalanceAfter);
        Assert.Equal(Now, tx.CreatedAt);
        Assert.Single(wallet.Transactions);
    }

    [Fact]
    public void Debit_DecreasesBalance()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 100m, null, Now);

        var tx = wallet.Apply(TransactionType.Debit, 30.5m, null, Now);

        Assert.Equal(69.5m, wallet.Balance);
        Assert.Equal(69.5m, tx.BalanceAfter);
    }

    [Fact]
    public void Debit_OfWholeBalance_IsAllowed()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 25m, null, Now);

        wallet.Apply(TransactionType.Debit, 25m, null, Now);

        Assert.Equal(0m, wallet.Balance);
    }

    [Fact]
    public void Debit_MoreThanBalance_IsRejected_AndNothingIsRecorded()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 10m, null, Now);

        Assert.Throws<InsufficientFundsException>(() => wallet.Apply(TransactionType.Debit, 10.01m, "BET_1", Now));

        Assert.Equal(10m, wallet.Balance);
        Assert.Single(wallet.Transactions);
        Assert.Null(wallet.FindByReference("BET_1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveAmount_IsRejected(decimal amount)
    {
        var wallet = Wallet.Open("p1");

        Assert.Throws<InvalidAmountException>(() => wallet.Apply(TransactionType.Credit, amount, null, Now));
        Assert.Empty(wallet.Transactions);
    }

    [Fact]
    public void SameReferenceTwice_IsRejected()
    {
        var wallet = Wallet.Open("p1");
        wallet.Apply(TransactionType.Credit, 10m, "REF", Now);

        Assert.Throws<DuplicateReferenceException>(() => wallet.Apply(TransactionType.Credit, 10m, "REF", Now));
        Assert.Equal(10m, wallet.Balance);
    }

    [Fact]
    public void Restore_BalanceIsSumOfTransactions()
    {
        var original = Wallet.Open("p1");
        original.Apply(TransactionType.Credit, 100m, null, Now);
        original.Apply(TransactionType.Debit, 40m, null, Now);
        original.Apply(TransactionType.Credit, 0.5m, null, Now);

        var restored = Wallet.Restore("p1", original.Transactions, version: 1);

        Assert.Equal(60.5m, restored.Balance);
    }
}
