# Task 3: BonusService review notes

1. `_bonusApiUrl` is never assigned. It's always null, so the request goes to the wrong URL without any error.
 Fixed by assigning and validating it in the constructor, and normalizing the trailing slash.

2. `.Result` inside an async method. Blocks the thread,and causes thread-pool starvation under load in ASP.NET Core.Replaced with `await`.

3. URL built by concatenation, `playerId` not escaped.

4. Throws a plain `Exception` with the whole response body in the message. Callers can't catch it specifically or
   check the status code, and the body can be huge or contain data we shouldn't log or return. Added
   BonusApiException with a `StatusCode`. The body only goes to the log, truncated.

5. No input validation. An empty `playerId` calls `/api/bonuses/active/`, which may be a different endpoint.
   Added `ArgumentException.ThrowIfNullOrWhiteSpace` and constructor null checks.

6. Case-sensitive JSON deserialization. The API sends camelCase and the model is PascalCase, so nothing maps.

7. Bad responses not handled, and the model is loose.The errors are wrapped in `BonusApiException`, and made `Bonus` a record with `required` members. Null and inactive entries are filtered out.

8. `HttpResponseMessage` not disposed. Keeps the connection busy, and the pool can run out under load. Added `using`.

9. No `CancellationToken`. If the request is aborted or the app shuts down, the HTTP call keeps going. Added the
   token and passed it through. A timeout is reported as a `BonusApiException`, not as a cancellation.

10. No interface, logging or resilience. Hard to mock in tests, nothing to look at when it fails, and every
    error or timeout goes straight to the user. Added `IBonusService` and logging, renamed the method to
    `GetActiveBonusesAsync`, and it now returns `IReadOnlyList<Bonus>`.
