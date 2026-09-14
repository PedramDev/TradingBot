# Roadmap

Only one phase should be actively implemented at a time.

## P0 — Data + Testing Infrastructure
Status: COMPLETE

Deliverables:
- .NET solution/projects
- build/test pipeline
- Candle/Symbol/Timeframe foundations
- native PostgreSQL Windows local environment
- Npgsql/EF Core wiring
- data provider port/interface
- candle validation
- duplicate/missing detection
- basic resampling
- isolated PostgreSQL integration-test database harness (native local PostgreSQL)
- deterministic fixtures
- CI-ready commands

No strategy logic.

## P1 — Candle Features + ATR
Status: COMPLETE

- True Range
- ATR
- range/body
- upper/lower wick
- ratios
- normalized candle features
- volatility percentile foundation

## P2 — Swing Structure
Status: COMPLETE

- swing definitions
- micro/minor/major hierarchy
- HH/HL/LH/LL
- confirmation timestamps
- BOS
- CHoCH
- wick vs close break
- false-break foundation

## P3 — Supply / Demand
Status: COMPLETE

- precise zone definitions
- RBR/DBR/DBD/RBD candidates
- proximal/distal
- base detection
- departure quality
- zone state
- invalidation
- merge
- nested zones

## P4 — FTB / Freshness
Status: COMPLETE

- touch semantics
- first valid return
- touch count
- penetration
- age
- persistence/restart correctness

## P5 — Gap / Imbalance
Status: COMPLETE

- detection
- direction
- ATR-normalized size
- fill %
- lifecycle

## P6 — Liquidity / Sweep
Status: COMPLETE

- swing liquidity
- equal highs/lows
- previous day high/low
- pool
- sweep/grab
- break
- lifecycle

## P7 — Market Regime
Status: COMPLETE

- bull/bear/range
- high/low volatility
- transition
- hysteresis
- confidence deferred: no deterministic validated P7 definition

## P8 — Spike / Displacement
Status: COMPLETE

- spike definition
- displacement definition
- speed
- body/range/ATR
- follow-through
- exhaustion candidates

## P9 — Shadow / Rejection / Acceptance
Status: COMPLETE

- wick context
- zone penetration
- close location
- time at price
- rejection vs acceptance

## P10 — Approach Quality
Status: COMPLETE

- approach speed
- compression
- candle-size change
- momentum toward zone
- return quality
- separate departure/approach scores

## P11 — Multi-Timeframe Context
Status: COMPLETE

- 15m entry
- 1h structure
- 4h context
- strict candle-close synchronization
- conflict representation

## P12 — Setup Detection
Status: COMPLETE

- canonical version/config-sensitive setup IDs
- Created/Watching/Triggered/Rejected/Expired lifecycle
- DemandFtb and SupplyFtb families
- deterministic lifecycle deduplication
- exact closed-bar expiry

## P13 — Hard Filters + Scoring + NO_TRADE
Status: COMPLETE

- hard gates
- score families
- correlated-feature safeguards
- reason codes
- ranking
- NO_TRADE

## P14 — Risk / RR
Status: COMPLETE

- entry variants
- invalidation
- stop models
- target models
- opposing zone/path-to-target
- RR
- position sizing foundation

The first Core real-data E2E is an explicitly approved post-P14 validation milestone. It validates P1-P14 without starting P15.

## P15 — Backtesting
Status: BLOCKED

- event/sequential engine
- realistic time semantics
- costs
- ambiguous-bar policy
- deterministic runs
- results persistence

## P16 — Replay + Visual Debugging Data
Status: BLOCKED

- candle-by-candle replay
- event timeline
- chart annotations API/data
- evidence snapshot

## P17 — Statistical Research
Status: BLOCKED

- expectancy
- profit factor
- drawdown
- R metrics
- MFE/MAE
- losing streak
- performance by setup/regime/session/symbol

## P18 — Walk Forward + Robustness
Status: BLOCKED

- out-of-sample
- walk-forward
- parameter sensitivity
- ablation
- Monte Carlo/bootstrap
- execution perturbation
- outlier dependence

## P19 — Score Calibration
Status: BLOCKED

- score buckets
- empirical probabilities
- calibration curves
- expected-value based selection

## P20 — Optional ML
Status: BLOCKED

Only after explicit approval.

## P21 — Paper / Shadow
Status: BLOCKED

- same strategy path as live
- simulated execution
- real-time comparison with backtest assumptions

## P22 — Live Execution
Status: BLOCKED

Only after explicit approval.

- exchange adapter
- order state machine
- idempotency
- partial fills
- exchange constraints

## P23 — Monitoring / Reconciliation / Kill Switch
Status: BLOCKED

- state reconciliation
- safety limits
- failure mode
- metrics
- alerts
- audit
