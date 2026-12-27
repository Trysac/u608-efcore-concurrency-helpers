# Runner saves changes and resolves conflicts per strategy

Status: accepted (generated, pending human review)

## Context

EF Core reports lost updates as DbUpdateConcurrencyException but leaves retrying and merging to the caller. A strategy such as ClientWins must run after a failed save and still return the operation's value, so the runner needs control of the save call.

## Decision

ConcurrencyRunner.ExecuteAsync creates a new context per attempt, runs the operation, and saves the changes itself. With ResolveStrategy.Retry it retries on a new context with exponential backoff and jitter through an injected TimeProvider. With ClientWins, StoreWins or Merge it resolves the conflicting entries from the database values and saves again within the same attempt. Deleted rows raise EntityDeletedException and are never retried. All errors derive from one base class with a stable code.

## Consequences

Operations must not call SaveChanges themselves. Merge compares column values with object equality and treats concurrency tokens as ordinary columns. Delays are testable with a fake TimeProvider. Pessimistic locks, distributed locks and network-failure retries are out of scope.
