# Task 2: Kafka, PaymentCompleted (pseudocode)

## 1. Producer (Payment Service)

```csharp
// Producer config:
//   acks = all                 - don't lose messages if a broker goes down
//   enable.idempotence = true  - no duplicates from the producer's own retries

async Task PublishPaymentCompletedAsync(Payment payment)
{
    var evt = new PaymentCompletedEvent
    {
        EventId       = Guid.NewGuid(),
        SchemaVersion = 1,
        PaymentId     = payment.PaymentId,  
        PlayerId      = payment.PlayerId,
        Amount        = payment.Amount,     
        Currency      = payment.Currency,
        OccurredAt    = payment.Timestamp,   
    };

    // Key = playerId: same player -> same partition, so a player's payments stay in order.
    // Still spreads well since there are many players. Currency would give hot partitions,
    // paymentId would lose the per-player ordering.
    await kafkaProducer.ProduceAsync(
        topic: "payment-completed",
        key:   payment.PlayerId,
        value: Serialize(evt),
        headers: { ["correlation-id"] = CorrelationId.Current });

    log.Info("Published PaymentCompleted {PaymentId} for {PlayerId}", evt.PaymentId, evt.PlayerId);
}
```

The "dual write" problem: If the payment is saved to the database and then the app crashes before
publishing, Accounting never hears about it. The standard fix is the transactional outbox:

```csharp
// 1. Save the payment and the event in one database transaction: both are stored, or neither is.
using (var tx = db.BeginTransaction())
{
    db.Payments.MarkCompleted(payment.PaymentId);
    db.Outbox.Insert(new OutboxMessage(key: payment.PlayerId, payload: Serialize(evt)));
    tx.Commit();
}

// 2. A background job publishes the outbox rows to Kafka and marks them as sent.
foreach (var message in db.Outbox.GetUnsent())
{
    await PublishPaymentCompletedAsync(...);
    db.Outbox.MarkSent(message.Id);   // crash before this = message sent twice, consumer handles it
}
```

---

## 2. Consumer (Accounting Service)

```sql
-- Dedupe table. Keyed by paymentId, not the offset: a resent message gets a new offset.
-- Lives in the same DB as the report tables so both are updated in one transaction.
CREATE TABLE processed_payments (
    payment_id   VARCHAR(64) PRIMARY KEY,
    processed_at TIMESTAMP NOT NULL
);
```

```csharp
// Consumer config:
//   group.id           = "accounting-service"
//   enable.auto.commit = false      - commit manually, only after the work is saved
//   auto.offset.reset  = earliest

const int MaxAttempts = 5;

consumer.Subscribe("payment-completed");

while (!stoppingToken.IsCancellationRequested)
{
    var message = consumer.Consume(stoppingToken);

    for (var attempt = 1; ; attempt++)
    {
        try
        {
            ProcessPayment(message);
            break;
        }
        catch (Exception ex) when (IsPermanent(ex))
        {
            // bad data, retrying won't help
            SendToDeadLetterQueue(message, ex, attempt);
            break;
        }
        catch (Exception ex) when (IsTransient(ex) && attempt < MaxAttempts)
        {
            // e.g. DB timeout - exponential backoff with jitter
            log.Warn(ex, "Attempt {Attempt} failed for offset {Offset}, retrying", attempt, message.Offset);
            await Task.Delay(Backoff(attempt));
        }
        catch (Exception ex)
        {
            SendToDeadLetterQueue(message, ex, attempt);
            break;
        }
    }

    // Committed after the DB write or the DLQ send. If we crash before this,
    // the message comes again and the dedupe check skips it.
    consumer.Commit(message);
}

void ProcessPayment(ConsumeResult message)
{
    var evt = Deserialize<PaymentCompletedEvent>(message.Value);
    Validate(evt);

    using var tx = db.BeginTransaction();

    var inserted = db.Execute(
        "INSERT INTO processed_payments (payment_id, processed_at) VALUES (@id, now()) ON CONFLICT DO NOTHING",
        new { id = evt.PaymentId });

    if (inserted == 0)
    {
        // already processed
        log.Info("Duplicate payment {PaymentId} skipped", evt.PaymentId);
        return;
    }

    db.Execute(
        """
        INSERT INTO player_payment_totals (player_id, currency, total) VALUES (@player, @currency, @amount)
        ON CONFLICT (player_id, currency) DO UPDATE SET total = player_payment_totals.total + @amount
        """,
        new { player = evt.PlayerId, currency = evt.Currency, amount = evt.Amount });

    tx.Commit();
    log.Info("Processed payment {PaymentId} for {PlayerId}", evt.PaymentId, evt.PlayerId);
}
```

### Dead-letter queue

```csharp
void SendToDeadLetterQueue(ConsumeResult message, Exception error, int attempts)
{
    // Original message unchanged + error details, so it can be replayed once fixed.
    kafkaProducer.Produce("payment-completed.dlq", new Message
    {
        Key     = message.Key,
        Value   = message.Value,
        Headers = {
            ["original-offset"] = message.Offset,
            ["error"]           = error.Message,
            ["attempts"]        = attempts,
            ["failed-at"]       = DateTime.UtcNow,
        }
    });

    log.Error(error, "Payment message at offset {Offset} sent to DLQ after {Attempts} attempts", message.Offset, attempts);
    metrics.Increment("payments.dead_lettered");
}
```

Replaying from the DLQ is safe because the consumer is idempotent. If the DB is down for a long time, it's better to
pause the consumer than to send every message to the DLQ.

## 3. Logging and monitoring

- Logs: every line includes paymentId, playerId, the partition/offset and the correlation id. Log retries as warnings and DLQ sends as errors.
- Consumer lag: the most important metric. If it keeps growing, the consumer is stuck or too slow.
- DLQ count: alert on any message, because each one is a payment missing from the reports.
- Retries and duplicates: a spike points to a failing dependency or to problems upstream.
