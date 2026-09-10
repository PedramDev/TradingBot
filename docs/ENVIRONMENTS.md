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

Suggested databases:
- `tradingbot_dev` for local application development
- `tradingbot_test_<run-id>` for isolated integration-test runs

Secrets:
- use `dotnet user-secrets` and/or environment variables
- never commit database passwords, exchange keys, OAuth tokens, or production connection strings

Integration-test safety:
- require an explicit test-admin connection
- generated DB names must begin with `tradingbot_test_`
- refuse drop/reset commands if the DB name fails the test-name guard
- never target `tradingbot_dev`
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
