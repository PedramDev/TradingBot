# Environment Policy

## Local Development

Operating model:
- Windows native
- .NET 10 SDK installed on Windows
- PostgreSQL installed/running natively as a Windows service
- Git native
- Hermes uses local terminal backend
- No Docker dependency for normal coding or tests
- No Testcontainers

Local databases:
- `trading_bot` for local application development
- `tradingbot_test_<run-id>` for isolated integration-test runs

Configuration:
- use standard .NET appsettings configuration
- `appsettings.Development.json` defines the non-secret fallback `ConnectionStrings:TradingBotDb` for local development
- the IntegrationTests project's `appsettings.json` defines `ConnectionStrings:TestAdmin`
- environment variables such as `ConnectionStrings__TradingBotDb` and `ConnectionStrings__TestAdmin` override JSON through normal .NET precedence
- `Verify-P0.ps1` imports a Windows user-scoped `ConnectionStrings__TestAdmin` into the test process when a process override is absent
- keep Development, Integration Test, and Production configuration separate
- never put the passwordless local `postgres` administrator connection into Production appsettings
- use user-secrets and/or environment overrides when credentials are required
- never commit database passwords, exchange keys, OAuth tokens, or production connection strings

Integration-test safety:
- load the explicit `ConnectionStrings:TestAdmin` connection from IntegrationTests configuration
- generated DB names must begin with `tradingbot_test_`
- refuse drop/reset commands if the DB name fails the test-name guard
- never target `trading_bot`
- never target a production host/database
- apply migrations before tests
- clean up the temporary DB in teardown/finally

## Production

Production is containerized.

Expected deployment components:
- TradingBot.Api Docker image/container
- TradingBot.Worker Docker image/container
- Docker Compose initially unless a different orchestrator is later chosen
- PostgreSQL may be:
  - a production PostgreSQL container with durable volume and backup policy, or
  - an external/managed PostgreSQL service

This choice is deferred until production infrastructure is defined.

## Production-like validation

Docker may be used locally/elsewhere only when the owner explicitly asks to validate production Dockerfiles/Compose/deployment behavior. It must not become a prerequisite for ordinary development or automated integration tests.

## CI

CI design is deferred. When added, it must provide a real PostgreSQL service without changing the local-development rule. The CI PostgreSQL mechanism may differ from Windows local development.
