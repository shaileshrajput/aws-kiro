# Testing Standards

## Backend
- xUnit + FluentAssertions + NSubstitute. AAA structure. One assert concept per test.
- Naming: MethodName_Scenario_ExpectedResult
- Integration tests use Testcontainers for SQL Server, Kafka, and the MQTT broker.
  Never mock the broker in integration tests; never hit a shared environment.
- Every bug fix starts with a failing test that reproduces the defect.

## Frontend
- Angular: <your runner — Karma/Jasmine or Jest>. Components tested via TestBed.
- No tests against real HTTP; use HttpTestingController.

## E2E
- Playwright, tagged @smoke / @regression.

## Coverage
- New and modified code: minimum 80% line coverage. Do not write tests that assert
  implementation details just to raise the number.