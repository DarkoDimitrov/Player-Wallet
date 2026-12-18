using PlayerWallet.Api.Domain;

namespace PlayerWallet.Api.Services;

public sealed record CreateTransactionResult(Transaction Transaction, decimal Balance, bool IsReplay);
