namespace PlayerWallet.Api.Domain;

public abstract class WalletException : Exception
{
    protected WalletException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

public sealed class InvalidAmountException : WalletException
{
    public InvalidAmountException(decimal amount)
        : base("invalid_amount", $"Amount must be greater than zero, but was {amount}.")
    {
    }
}

public sealed class InsufficientFundsException : WalletException
{
    public InsufficientFundsException(string playerId, decimal balance, decimal amount)
        : base("insufficient_funds", $"Player '{playerId}' has a balance of {balance}, which is not enough for a debit of {amount}.")
    {
    }
}

public sealed class DuplicateReferenceException : WalletException
{
    public DuplicateReferenceException(string playerId, string reference)
        : base("duplicate_reference", $"Reference '{reference}' was already used for a different transaction of player '{playerId}'.")
    {
    }
}

public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string playerId)
        : base($"Wallet of player '{playerId}' was modified by another request.")
    {
    }
}
