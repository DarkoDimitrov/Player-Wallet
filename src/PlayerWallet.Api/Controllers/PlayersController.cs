using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using PlayerWallet.Api.Contracts;
using PlayerWallet.Api.Services;

namespace PlayerWallet.Api.Controllers;

[ApiController]
[Route("api/players/{playerId}")]
public sealed class PlayersController : ControllerBase
{
    private readonly IWalletService _walletService;
    private readonly IValidator<CreateTransactionRequest> _validator;

    public PlayersController(IWalletService walletService, IValidator<CreateTransactionRequest> validator)
    {
        _walletService = walletService;
        _validator = validator;
    }

    [HttpPost("transactions")]
    [ProducesResponseType(typeof(CreateTransactionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CreateTransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CreateTransactionResponse>> CreateTransaction(
        string playerId, CreateTransactionRequest request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        var result = await _walletService.CreateTransactionAsync(
            playerId,
            TransactionTypes.Parse(request.Type),
            request.Amount,
            request.Reference?.Trim(),
            cancellationToken);

        var response = new CreateTransactionResponse(TransactionResponse.FromTransaction(result.Transaction), result.Balance);

        if (result.IsReplay)
        {
            return Ok(response);
        }

        return CreatedAtAction(nameof(GetTransaction), new { playerId, transactionId = result.Transaction.Id }, response);
    }

    [HttpGet("balance")]
    [ProducesResponseType(typeof(BalanceResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<BalanceResponse>> GetBalance(string playerId, CancellationToken cancellationToken)
    {
        var balance = await _walletService.GetBalanceAsync(playerId, cancellationToken);
        return Ok(new BalanceResponse(playerId, balance));
    }

    [HttpGet("transactions")]
    [ProducesResponseType(typeof(TransactionHistoryResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TransactionHistoryResponse>> GetTransactions(string playerId, CancellationToken cancellationToken)
    {
        var transactions = await _walletService.GetTransactionsAsync(playerId, cancellationToken);
        var items = transactions.Select(TransactionResponse.FromTransaction).ToList();

        return Ok(new TransactionHistoryResponse(playerId, items));
    }

    [HttpGet("transactions/{transactionId:guid}")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> GetTransaction(
        string playerId, Guid transactionId, CancellationToken cancellationToken)
    {
        var transaction = await _walletService.GetTransactionAsync(playerId, transactionId, cancellationToken);
        if (transaction == null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Transaction not found");
        }

        return Ok(TransactionResponse.FromTransaction(transaction));
    }
}
