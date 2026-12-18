namespace PlayerWallet.Api.Domain;

public sealed class Wallet
{
    private readonly List<Transaction> _transactions;

    private Wallet(string playerId, IEnumerable<Transaction> transactions, long version)
    {
        PlayerId = playerId;
        Version = version;
        _transactions = transactions.ToList();
        Balance = _transactions.Sum(t => t.SignedAmount);
    }

    public string PlayerId { get; }

    public decimal Balance { get; private set; }

    public long Version { get; }

    public IReadOnlyList<Transaction> Transactions => _transactions;

    public static Wallet Open(string playerId) => new(playerId, Enumerable.Empty<Transaction>(), 0);

    public static Wallet Restore(string playerId, IEnumerable<Transaction> transactions, long version) =>
        new(playerId, transactions, version);

    public Transaction? FindByReference(string reference) =>
        _transactions.FirstOrDefault(t => t.Reference == reference);

    public Transaction Apply(TransactionType type, decimal amount, string? reference, DateTimeOffset now)
    {
        if (amount <= 0)
        {
            throw new InvalidAmountException(amount);
        }

        if (reference != null && FindByReference(reference) != null)
        {
            throw new DuplicateReferenceException(PlayerId, reference);
        }

        var newBalance = type == TransactionType.Credit ? Balance + amount : Balance - amount;
        if (newBalance < 0)
        {
            throw new InsufficientFundsException(PlayerId, Balance, amount);
        }

        var transaction = new Transaction(Guid.NewGuid(), PlayerId, type, amount, reference, now, newBalance);
        _transactions.Add(transaction);
        Balance = newBalance;

        return transaction;
    }
}
