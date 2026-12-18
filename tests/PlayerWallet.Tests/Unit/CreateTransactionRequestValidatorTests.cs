using PlayerWallet.Api.Contracts;
using PlayerWallet.Api.Validators;

namespace PlayerWallet.Tests.Unit;

public class CreateTransactionRequestValidatorTests
{
    private readonly CreateTransactionRequestValidator _validator = new();

    [Theory]
    [InlineData("credit")]
    [InlineData("debit")]
    [InlineData("CREDIT")]
    public void ValidRequest_Passes(string type)
    {
        var result = _validator.Validate(new CreateTransactionRequest { Amount = 50.25m, Type = type, Reference = "REF" });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.001)]
    [InlineData(1_000_000.01)]
    public void InvalidAmount_Fails(decimal amount)
    {
        var result = _validator.Validate(new CreateTransactionRequest { Amount = amount, Type = "credit" });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTransactionRequest.Amount));
    }

    [Theory]
    [InlineData("")]
    [InlineData("refund")]
    [InlineData("1")]
    public void InvalidType_Fails(string type)
    {
        var result = _validator.Validate(new CreateTransactionRequest { Amount = 10, Type = type });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTransactionRequest.Type));
    }

    [Fact]
    public void BlankReference_Fails()
    {
        var result = _validator.Validate(new CreateTransactionRequest { Amount = 10, Type = "credit", Reference = "  " });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTransactionRequest.Reference));
    }
}
