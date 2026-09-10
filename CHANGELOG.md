# Starter Pack Changelog

## v2 — Native Windows Local Development

- Removed Testcontainers from the local test architecture.
- Local PostgreSQL is now a native Windows service.
- Integration tests use isolated temporary PostgreSQL databases.
- Added safeguards preventing tests from targeting development/production databases.
- Docker/Docker Compose are reserved for production/deployment validation.
- Updated Hermes instructions, P0 acceptance criteria, testing, database, roadmap, architecture, and initial prompt.
- Added `docs/ENVIRONMENTS.md`.

## v4 — Hermes profile detection fix

- Fixed PowerShell setup when the `tradingbot` profile already exists.
- Profile existence now uses `hermes profile show <name>` exit status instead of parsing `hermes profile list` text.
- Setup is idempotent with respect to an existing profile and preserves auth/sessions/skills.
