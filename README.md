# Player Wallet

## Running it

Requires the .NET 8 SDK.

```
dotnet run --project src/PlayerWallet.Api
dotnet test
```

The API runs on http://localhost:5024, and Swagger is at `/swagger`. There are sample requests in `src/PlayerWallet.Api/PlayerWallet.http`.

## Endpoints

- `POST /api/players/{playerId}/transactions`: credit or debit
- `GET /api/players/{playerId}/balance`
- `GET /api/players/{playerId}/transactions`: confirmed transactions, newest first
- `GET /api/players/{playerId}/transactions/{transactionId}`

Example body:

```json
{ "amount": 50.0, "type": "credit", "reference": "WELCOME_BONUS_001" }
```

## Notes

- The balance can't go negative. A debit over the balance returns 422 and isn't saved.
- `reference` is optional and makes a request safe to retry. The same reference with the same data returns the original transaction (200). The same reference with different data returns 409.
- Concurrent requests for the same player are handled with a version check on save. On a conflict, the request is retried against the latest balance.
- Errors are returned as ProblemDetails (400 validation, 404, 409, 422).
- Storage is in memory, so data is lost on restart.
- A player doesn't need to be created first. An unknown player has a balance of 0.

The other two tasks are in `kafka/` and `bonus-service/`.
