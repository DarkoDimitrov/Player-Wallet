using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using PlayerWallet.Api.Contracts;

namespace PlayerWallet.Tests.Integration;

public class PlayersApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public PlayersApiTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private static string NewPlayer() => $"player-{Guid.NewGuid():N}";

    private Task<HttpResponseMessage> Post(string playerId, object body) =>
        _client.PostAsJsonAsync($"/api/players/{playerId}/transactions", body);

    private async Task<decimal> GetBalance(string playerId) =>
        (await _client.GetFromJsonAsync<BalanceResponse>($"/api/players/{playerId}/balance"))!.Balance;

    [Fact]
    public async Task Credit_Returns201_WithTransactionAndBalance()
    {
        var player = NewPlayer();

        var response = await Post(player, new { amount = 50.0, type = "credit", reference = "WELCOME_BONUS_001" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CreateTransactionResponse>();
        Assert.Equal(50m, body!.Balance);
        Assert.Equal("credit", body.Transaction.Type);

        var fetched = await _client.GetFromJsonAsync<TransactionResponse>(response.Headers.Location);
        Assert.Equal(body.Transaction.Id, fetched!.Id);
    }

    [Fact]
    public async Task SameRequestTwice_Returns200_AndCreditsOnce()
    {
        var player = NewPlayer();
        var request = new { amount = 50.0, type = "credit", reference = "REF-1" };

        await Post(player, request);
        var second = await Post(player, request);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(50m, await GetBalance(player));
    }

    [Fact]
    public async Task SameReferenceDifferentAmount_Returns409()
    {
        var player = NewPlayer();
        await Post(player, new { amount = 50.0, type = "credit", reference = "REF-1" });

        var response = await Post(player, new { amount = 99.0, type = "credit", reference = "REF-1" });

        await AssertProblem(response, HttpStatusCode.Conflict, "duplicate_reference");
    }

    [Fact]
    public async Task DebitMoreThanBalance_Returns422()
    {
        var player = NewPlayer();
        await Post(player, new { amount = 20, type = "credit" });

        var response = await Post(player, new { amount = 20.01, type = "debit" });

        await AssertProblem(response, HttpStatusCode.UnprocessableEntity, "insufficient_funds");
        Assert.Equal(20m, await GetBalance(player));
    }

    [Theory]
    [InlineData(0, "credit")]
    [InlineData(-10, "credit")]
    [InlineData(1.001, "credit")]       
    [InlineData(1_000_000.01, "credit")] 
    [InlineData(10, "refund")]       
    [InlineData(10, "1")]               
    public async Task InvalidRequest_Returns400(double amount, string type)
    {
        var response = await Post(NewPlayer(), new { amount, type });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TypeIsCaseInsensitive()
    {
        var response = await Post(NewPlayer(), new { amount = 10, type = "CREDIT" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task MissingFields_Returns400_ListingEachField()
    {
        var response = await Post(NewPlayer(), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Amount", problem!.Errors.Keys);
        Assert.Contains("Type", problem.Errors.Keys);
    }

    [Fact]
    public async Task Balance_ReflectsCreditsAndDebits()
    {
        var player = NewPlayer();
        await Post(player, new { amount = 100, type = "credit" });
        await Post(player, new { amount = 49.5, type = "debit" });

        Assert.Equal(50.5m, await GetBalance(player));
    }

    [Fact]
    public async Task History_ReturnsConfirmedTransactions_NewestFirst()
    {
        var player = NewPlayer();
        await Post(player, new { amount = 100, type = "credit", reference = "first" });
        await Post(player, new { amount = 10, type = "debit", reference = "second" });
        await Post(player, new { amount = 1000, type = "debit", reference = "rejected" });

        var history = await _client.GetFromJsonAsync<TransactionHistoryResponse>($"/api/players/{player}/transactions");

        Assert.Equal(new[] { "second", "first" }, history!.Transactions.Select(t => t.Reference));
    }

    [Fact]
    public async Task UnknownTransaction_Returns404()
    {
        var response = await _client.GetAsync($"/api/players/{NewPlayer()}/transactions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(code, ((JsonElement)problem!.Extensions["code"]!).GetString());
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }
}
