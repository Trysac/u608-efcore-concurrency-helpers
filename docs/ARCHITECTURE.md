# Architecture

`Trysac.EfcoreConcurrencyHelpers` is a small library on top of EF Core (relational).

## Components

- `ConcurrencyRunner.ExecuteAsync`: for each attempt it creates a context with the caller's factory, runs the operation, then calls `SaveChangesAsync` itself. The operation must not save.
- `RetryOptions`: `MaxAttempts` (1 to 100), exponential `BaseDelay` with `Jitter`, `MaxDelay`, `Strategy`, and an injected `TimeProvider` and random source.
- `ResolveStrategy`: `Retry` (new context, run again), `ClientWins`, `StoreWins` and `Merge`. The last three resolve inside the same attempt using the database values of the conflicting entries, then save once more.
- `ConflictReport` and the exceptions, all deriving from `ConcurrencyHelpersException` with a stable `Code`: `ConcurrencyExhaustedException`, `MergeConflictException`, `EntityDeletedException`.

## Rules

- A row deleted by another context is detected for every strategy and never retried.
- Only `DbUpdateConcurrencyException` is retried; every other exception reaches the caller on the first attempt.
- Delays use `TimeProvider.CreateTimer`, so tests inject a clock; cancellation during a delay throws `OperationCanceledException` and starts no further attempt.
- Messages carry names and keys only, never column values; values are on the exception properties.
- Out of scope: pessimistic locks, distributed locks, network-failure retries.
