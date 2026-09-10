# Execution and Safety

This file applies mostly to later phases.

## Gating sequence

No live auto trading until explicit approval after:
1. historical backtest
2. replay
3. walk-forward
4. robustness
5. paper trading
6. shadow trading
7. small live validation

## Execution separation

Alpha/analysis:
- should we trade?
- where?
- when?

Risk:
- how much?
- stop?
- target?

Execution:
- how is the order submitted/fill handled?

Do not mix these concerns.

## Order state machine

Eventually support:
- Created
- Submitted
- Acknowledged
- PartiallyFilled
- Filled
- Cancelled
- Rejected

## Required safety

- idempotent client/order IDs
- reconciliation with exchange
- no duplicate order after retry
- protect against stale signals
- exchange-side stop/protection where feasible
- connection failure policy
- market-data failure policy
- no new trades on unknown position state
- max daily loss / max drawdown controls
- max exposure
- correlation exposure controls later
- spread/slippage limits
- kill switch

## API credentials

- never store in Git
- never log secrets
- load from secret/environment mechanism
- least privilege
- trading/read only
- withdrawal permission disabled

## Failure default

When state is uncertain, prefer:
`NO_NEW_TRADE`

Unknown/unsafe state should not trigger new risk.

## Reconciliation

Compare internal state with venue:
- orders
- fills
- positions
- balances where required
- protective orders

Mismatch should create an audit/alert and block new trades until reconciled according to policy.
