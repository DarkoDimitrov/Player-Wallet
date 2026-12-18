using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Contracts;

// Maps the API's "credit"/"debit" strings to the enum. Enum.TryParse is not used because it also accepts numbers like "1".
public static class TransactionTypes
{
    public const string Credit = "credit";
    public const string Debit = "debit";

    public static bool IsValid(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized == Credit || normalized == Debit;
    }

    public static TransactionType Parse(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            Credit => TransactionType.Credit,
            Debit => TransactionType.Debit,
            _ => throw new ArgumentException($"Unknown transaction type '{value}'.", nameof(value))
        };
    }

    public static string ToName(TransactionType type)
    {
        return type == TransactionType.Credit ? Credit : Debit;
    }
}
