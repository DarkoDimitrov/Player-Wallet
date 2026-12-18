namespace PlayerWallet.Api.Contracts;

public sealed class CreateTransactionRequest
{
    public decimal Amount { get; init; }

    public string Type { get; init; } = string.Empty;

    public string? Reference { get; init; }
}
