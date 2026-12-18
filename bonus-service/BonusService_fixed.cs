using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Bonuses;

public sealed record Bonus
{
    public required string Id { get; init; }

    public required decimal Amount { get; init; }

    public required bool IsActive { get; init; }
}
public sealed class BonusApiException : Exception
{
    public BonusApiException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode? StatusCode { get; }
}

public interface IBonusService
{
    Task<IReadOnlyList<Bonus>> GetActiveBonusesAsync(string playerId, CancellationToken cancellationToken = default);
}

public sealed class BonusService : IBonusService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly Uri _baseUri;
    private readonly ILogger<BonusService> _logger;

    public BonusService(HttpClient httpClient, string bonusApiUrl, ILogger<BonusService> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(bonusApiUrl);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        // [#1] Trim the trailing slash and add one, so we can safely append relative paths.
        _baseUri = new Uri(bonusApiUrl.TrimEnd('/') + "/");
        _logger = logger;
    }

    public async Task<IReadOnlyList<Bonus>> GetActiveBonusesAsync(string playerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerId);   // [#5]

        // [#3] Build the URI and escape the player id.
        var requestUri = new Uri(_baseUri, $"api/bonuses/active/{Uri.EscapeDataString(playerId)}");

        try
        {
            // [#2] await instead of .Result: no blocking, no deadlocks. [#8] The response is disposed with 'using'.
            // [#9] The cancellation token is passed to every call.
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                // [#4] The response body goes to the logs, not into the exception message,
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Bonus API returned {StatusCode} for player {PlayerId}: {Body}",
                    (int)response.StatusCode, playerId, body.Length > 500 ? body[..500] : body);

                throw new BonusApiException(
                    $"Bonus API returned {(int)response.StatusCode} for player '{playerId}'.", response.StatusCode);
            }

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return Array.Empty<Bonus>();
            }

            // [#7] 
            var bonuses = await response.Content.ReadFromJsonAsync<List<Bonus>>(JsonOptions, cancellationToken)
                          ?? throw new BonusApiException("Bonus API returned an empty (null) response.", response.StatusCode);

            return bonuses.Where(b => b != null && b.IsActive).ToList();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Bonus API could not be reached for player {PlayerId}", playerId);
            throw new BonusApiException("Bonus API could not be reached.", ex.StatusCode, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The caller didn't cancel, so this was the HttpClient timeout.
            _logger.LogError(ex, "Bonus API timed out for player {PlayerId}", playerId);
            throw new BonusApiException("Bonus API request timed out.", innerException: ex);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {

            _logger.LogError(ex, "Bonus API returned an invalid response for player {PlayerId}", playerId);
            throw new BonusApiException("Bonus API returned an invalid response.", innerException: ex);
        }
    }
}

// [#10] Registration (Program.cs). IHttpClientFactory manages the HttpClient's lifetime (no socket exhaustion),
// and the standard resilience handler (package Microsoft.Extensions.Http.Resilience) adds retries with backoff,
// a circuit breaker and timeouts. Retrying is safe because this is a GET.
//
//   builder.Services
//       .AddHttpClient<IBonusService, BonusService>((client, sp) => new BonusService(
//           client,
//           builder.Configuration["BonusApi:BaseUrl"]!,
//           sp.GetRequiredService<ILogger<BonusService>>()))
//       .AddStandardResilienceHandler();
