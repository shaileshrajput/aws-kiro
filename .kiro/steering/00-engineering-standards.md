# Engineering Standards

## Non-negotiables
- Never change public API contracts or Kafka/MQTT message schemas without an explicit versioning task.
- Never modify code outside the service named in the current spec.
- Every change must compile and pass existing tests before being proposed.

## Architecture
- Layering: API → Application → Domain → Infrastructure. No inward-out references.
- Dependencies via constructor injection only. No service locator, no statics.

## Errors and resiliency
- All external calls (HTTP, DB, broker) wrapped in Polly retry + circuit breaker.
- Never swallow exceptions. Log with correlation ID and rethrow or map to ProblemDetails.

## Logging
- Structured logging (Serilog). No PII, secrets, tokens, or full payloads in logs.
- Every request/message carries a CorrelationId propagated across service and broker hops.