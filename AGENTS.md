# Agent Instructions — TradingBot

This file is a portable companion to `.hermes.md` for tools that understand AGENTS.md.

Primary stack: C# / .NET 10 LTS / PostgreSQL / Npgsql / EF Core / xUnit. Local development/tests run natively on Windows with native PostgreSQL. Docker is production/deployment-only.

Python is not part of the core stack and must not be introduced without explicit owner approval.

Read `docs/MASTER_SPEC.md`, `docs/ROADMAP.md`, `docs/ARCHITECTURE.md`, `docs/STRATEGY_RULES.md`, `docs/TESTING.md`, and `docs/DEFINITION_OF_DONE.md` before implementing phases.

Work one roadmap phase at a time. Define rules mathematically, prevent look-ahead, write tests, run regressions, update docs, then commit. Do not jump ahead to live trading or ML.

Core design principles:
- Modular Monolith first
- deterministic market logic
- UTC timestamps
- raw data separated from derived data
- hard filters separated from soft scoring
- BUY / SELL / NO_TRADE
- WHERE / WHEN / HOW separation
- PostgreSQL as primary persistence
- in-memory sequential backtest processing after efficient data loading
- strategy/feature/dataset versioning
- full auditability and replay

Local policy: never introduce Testcontainers or Docker into ordinary development/integration tests. Test databases must be isolated from development/production databases.
