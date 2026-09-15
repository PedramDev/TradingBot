# R5 First Real-Data JT-PIVOT Experiment

## Status

- Experiment specification: `R5.EXPERIMENT.V1`
- Execution status: COMPLETE
- Validation decision: `Passed`
- Final claim status: `Supported`
- Research-only: yes
- Live eligible: no

## Research question

Using only completed XAUTUSDT M15 candles available at each event timestamp,
`JT-PIVOT-001/v1` with `PivotParameters.Default` produces at least one causally
confirmed pivot whose `ConfirmationTimeUtc` falls inside the untouched validation
interval `[2026-08-01T00:00:00Z, 2026-09-01T00:00:00Z)`.

Null hypothesis: `JT-PIVOT-001/v1` produces zero causally confirmed pivots inside
that validation interval, or integrity, replay, or causality verification fails.

This is a detector-presence and causality experiment. It is **not** a profitability
experiment and must not be used to make claims about expectancy, edge, execution
quality, or live-trading suitability.

## Frozen configuration

- Mode: `DETECTOR_ONLY`
- Detector: `JT-PIVOT-001/v1`
- Feature version: `JT-PIVOT-001-FEATURES-V1`
- Parameters: LeftWindow `3`, RightWindow `3`, MinimumRetracement `0.38`, MACD
  `12/26/9`, `RejectTies`, outside bars `Reject`
- Dataset definition: `de0166dd-a807-5ac6-bb96-836c156ced3e`
- Dataset version: `binance-spot-xautusdt-15m-20260601-20260901-v1`
- Dataset content SHA-256:
  `74926f08e8ccdc906c1d23ce5c53c86cea2a99b66468b3b1f4482e5faf1da0bc`
- Training interval: `[2026-06-01T00:00:00Z, 2026-08-01T00:00:00Z)`
- Validation interval: `[2026-08-01T00:00:00Z, 2026-09-01T00:00:00Z)`
- Warm-up: load the full dataset before split; classify evidence by
  `ConfirmationTimeUtc`
- Validation method: `CHRONOLOGICAL_HOLDOUT_V1`
- Primary metric: validation confirmed-pivot count
- Supporting threshold: at least one confirmed validation pivot
- Parameter search: `NONE`
- Comparator: `NONE`
- Execution model metadata: `deterministic-ohlc-v1`, zero costs, `StopFirst`
- Random seed: `null`
- No `ITradeIntentStrategy` was injected

## Persisted identities

- Owner-approval ResearchSourceId: `036c356f-c2f4-41c3-a0e2-93bf1e3c86a8`
- ClaimId: `bcbe3aa5-94e0-473f-a018-7c81e9bf580c`
- StrategyDefinitionId: `c2923c4d-ab11-46cd-8b22-aaeb60ceae33`
- StrategyVersionId: `cb0ed8a0-63de-462d-a94c-d84878ed7e72`
- ExperimentId: `65acd0fb-d000-4d5b-b2d5-3133e49f1ee4`
- RunId: `bd8d21b6-c9c5-4b28-88b7-26dc9bd05de9`
- ValidationResultId: `a3ee9df8-c423-416b-b42d-07cbc6deb17f`
- Configuration SHA-256:
  `23055ba88cf813ff25e64373360196e183cfcb76f3192bd4371d11be0b38847a`
- Idempotency key:
  `r5-v1:7ab9d63982245e3f53285dc1577fec0885de547b7f4301e9e99bdebbc95ee1b1`

## Result

- Dataset identity, source provenance, exact 15-minute intervals, and content integrity: passed
- Persisted configuration identity: passed
- Persisted-evidence exact replay: passed
- Causality/prefix availability: passed
- Total confirmed pivots: `2,543`
- Training confirmed pivots: `1,705`
- Validation confirmed pivots: `838`
- Trade count: `0`
- Gross PnL: `0`
- Net PnL: `0`
- Spread, commission, slippage, and swap costs: `0`
- Initial claim status: `Proposed`
- Final claim status: `Supported`
- Validation decision: `Passed`

The zero-trade and zero-PnL result is structural and expected because this run
validated a feature detector and injected no trade-intent strategy. It is not
negative or positive profitability evidence.

## Reproducibility evidence

The first execution and immediate retry returned the same run, experiment,
configuration hash, idempotency key, pivot counts, trade count, and verdict.
Read-only PostgreSQL verification found exactly one owner-approval source, claim,
strategy definition, strategy version, experiment, run, and validation result for
the identities above; the run contains 2,543 persisted pivot events and zero trades.

The original pre-checkpoint canonical JSON reports were byte-identical across the
first run and retry, SHA-256
`ad361a23380a2b23deb01db59c2fc140074c5d2a652fdff1f69373f6de8fcc3a`.
The original pre-checkpoint Markdown reports were byte-identical, SHA-256
`f6c5fb28319e5954c43ccd470e1fc265acb16b3cce9586524151310b094c3a60`.

Those original reports identify base commit
`85bd916cf7f1e1b04e4fdf8b94a0e01a486b991c` and truthfully record that the R5
execution-host implementation was uncommitted in the working tree at execution.

After the reviewed R5 implementation was committed, the experiment and immediate
retry were rerun from clean checkpoint
`2088931a7a0e984ec9a113dff31d6ecdad87799f`. The canonical JSON reports were
byte-identical with SHA-256
`e9f69a04f3ae480392690a65118eed2a1acb34a5247889989652189301bbe0ee`; the
Markdown reports were byte-identical with SHA-256
`4da671852864c9ff933885b823d2972709f783b93e6b0f7ad7bb1325b31770fc`.
The clean report records `WorkingTreeDirty=false`, and its persisted run,
validation, and claim identities match the original execution.

Commit `2088931a7a0e984ec9a113dff31d6ecdad87799f` is the authoritative clean R5
executable checkpoint. Later documentation-only consolidation commits do not
change the R5 binaries or semantic evidence. A report generated from such a later
clean commit records that checkout's commit SHA, so its report bytes and SHA-256
necessarily differ even though its configuration hash, idempotency key, persisted
identities, pivot counts, validation decision, and verdict remain identical.

Final verification passed 171 Research tests (27 Domain, 98 Application, 41
PostgreSQL Infrastructure integration, and 5 R5 host tests) and 441 Core tests
(433 unit and 8 PostgreSQL integration). Both Release builds, formatting,
vulnerability scanning, diff validation, and EF pending-model validation also
passed.

## Limitations

- One fixed detector configuration was evaluated on one symbol, timeframe, and
  three-month dataset.
- No parameter search, comparator, optimization, trade strategy, sizing, risk,
  order simulation, or execution inference was authorized.
- The outcome supports only the narrowly stated detector-presence claim.
- It does not authorize R6, P15, paper trading, shadow trading, or live trading.
