# Architecture / Strategy Decision Log

Append decisions; do not erase historical decisions. Supersede them explicitly.

---

## ADR-001 — Core Technology
Status: Accepted

Decision:
Use C# and .NET 10 LTS for the complete core system.

Python is excluded from the core project unless explicitly approved for a narrowly isolated future task.

Reason:
Primary engineering stack is .NET and maintaining one core runtime reduces operational and cognitive complexity.

---

## ADR-002 — Primary Database
Status: Accepted

Decision:
Use PostgreSQL as primary persistence.

Use EF Core/Npgsql for domain persistence and normal CRUD. Allow Dapper/raw Npgsql for measured performance-critical paths.

Reason:
Strong relational model, transactional behavior, mature .NET driver/provider, suitable for research metadata and candle storage.

---

## ADR-003 — Architecture
Status: Accepted

Decision:
Start with a Modular Monolith.

Reason:
The modules need shared deterministic domain/research logic. Microservices would add operational complexity before scaling requirements are demonstrated.

---

## ADR-004 — Backtest Data Access
Status: Accepted

Decision:
Avoid per-candle database queries.
Read/stream historical ranges efficiently, execute sequentially in memory, persist results efficiently.

Reason:
Determinism and throughput.

---

## ADR-005 — Research Before Live
Status: Accepted

Decision:
No live auto trading before historical, replay, walk-forward, robustness, paper, and shadow validation plus explicit owner approval.

Reason:
Prevent unvalidated strategy logic from becoming execution risk.

---

## ADR-006 — Strategy Concepts
Status: Accepted

Decision:
Supply/Demand, FTB, Gap, Liquidity, Spike, Shadow, BOS, CHoCH, Approach Quality and related concepts are treated as hypotheses until precisely defined and validated.

Reason:
Visual trading concepts are ambiguous until converted into deterministic rules.

---

## ADR-007 — Local Development and Test Environment
Status: Accepted

Decision:
Local development and automated tests run natively on Windows. PostgreSQL runs as a native Windows service. Docker and Testcontainers are not used for ordinary local development or tests.

Integration tests use isolated temporary PostgreSQL databases and must never target development or production databases.

Docker/Docker Compose are reserved for production deployment and explicit production-like deployment validation.

Reason:
This matches the owner's development workflow and avoids requiring a local Docker runtime while retaining real PostgreSQL semantics in integration tests.

Consequences:
The test harness must safely create/migrate/drop isolated local PostgreSQL test databases, and CI/other environments will need an explicit PostgreSQL service strategy.

---

## Template

### ADR-XXX — Title
Status: Proposed / Accepted / Superseded

Decision:

Context:

Alternatives considered:

Reason:

Consequences:
