# Definition of Done

A roadmap phase is complete only when all applicable items are satisfied.

## Design

- [ ] Scope is documented.
- [ ] Mathematical/deterministic definitions are documented.
- [ ] Assumptions are explicit.
- [ ] Configurable parameters are identified.
- [ ] No unresolved ambiguity has been silently encoded.

## Implementation

- [ ] Smallest correct implementation is complete.
- [ ] No unused speculative architecture was added.
- [ ] Public/domain APIs are strongly typed.
- [ ] UTC/time semantics are explicit.
- [ ] No prohibited Python dependency exists.
- [ ] No Docker/Testcontainers dependency has been introduced into the local development/test path.
- [ ] No secrets are committed.

## Correctness

- [ ] Unit tests pass.
- [ ] Edge-case tests pass.
- [ ] Temporal/look-ahead tests pass.
- [ ] Integration tests pass where applicable.
- [ ] Full existing regression suite passes.
- [ ] Deterministic rerun produces the same logical result.

## Data/Research

- [ ] Feature/output version is recorded where applicable.
- [ ] Input provenance can be traced.
- [ ] No future leakage is identified.
- [ ] Backtest assumptions are explicit where applicable.

## Documentation

- [ ] ROADMAP status updated.
- [ ] DECISIONS updated if a meaningful decision was made.
- [ ] Relevant domain/strategy docs updated.
- [ ] Breaking behavior changes documented.

## Git

- [ ] Working tree reviewed.
- [ ] Generated secrets/artifacts excluded.
- [ ] Commit has a phase-specific message.

Suggested commit:
`P<N>: <short completed capability>`

## Hard stop

Do not start the next roadmap phase until the current phase satisfies this checklist.
