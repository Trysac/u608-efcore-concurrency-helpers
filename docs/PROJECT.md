# Project record

## Objective

Optimistic concurrency for EF Core with bounded retry, conflict resolution by strategy and a clear report of the conflicting values.

## Scope

- In scope: the public API `ConcurrencyRunner`, `RetryOptions`, `ResolveStrategy`, `ConflictReport` and the exceptions, documented in [README.md](../README.md) and tested.
- Out of scope: pessimistic locks, distributed locks, retries for network failures, and anything that needs dependencies or I/O beyond EF Core relational.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 261116 / 42026      |
| Hours (human)           | pending measurement |
| Cost (USD)              | 0.3360              |
