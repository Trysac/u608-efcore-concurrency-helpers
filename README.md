# efcore-concurrency-helpers

Optimistic concurrency for EF Core with bounded retry, conflict resolution by strategy and a clear report of the conflicting values.

EF Core detects a lost update with `DbUpdateConcurrencyException` but leaves the retry and the merge to the caller. This library runs the operation again a limited number of times, on a new `DbContext` per attempt, and resolves the conflict with an explicit strategy or reports it with the three conflicting values.

## Install

The package is not published yet; reference the project from this repository:

```
git clone https://github.com/Trysac/u608-efcore-concurrency-helpers
dotnet add <your project> reference u608-efcore-concurrency-helpers/src/Library.csproj
```

Target framework: `net10.0`. Dependency: `Microsoft.EntityFrameworkCore.Relational` 10.x.

## Usage

The operation changes tracked entities and returns a value; the runner calls `SaveChangesAsync` itself. Each attempt uses a new context from the factory.

```csharp
using Trysac.EfcoreConcurrencyHelpers;
var result = await ConcurrencyRunner.ExecuteAsync(
    () => new ShopContext(connection),
    async (db, ct) => { var p = await db.Products.FirstAsync(ct); p.Price += 1; return p.Id; },
    new RetryOptions { MaxAttempts = 3, Strategy = ResolveStrategy.Merge });
Console.WriteLine(result.Attempts);
```

`ShopContext` stands for any `DbContext` whose entities have a concurrency token.

## Public API

- `ConcurrencyRunner.ExecuteAsync<TContext, TResult>(factory, operation, options, cancellationToken)` returns `ConcurrencyResult<TResult>` with `Value` and `Attempts` (starting at 1). The operation must not call `SaveChanges`.
- `RetryOptions`: `MaxAttempts` (1 to 100, default configured in the type), `BaseDelay` (must not be negative), `MaxDelay` (must not be negative), `Jitter` (0 to 1), `Strategy`, and optional `TimeProvider` and random source. A null options argument means the defaults.
- `ResolveStrategy`: `Retry` (default; the operation runs again on a new context), `ClientWins` (keeps the local value), `StoreWins` (keeps the database value), `Merge` (accepts changes to different columns; a same-column change is a conflict).
- `ConflictReport`: `EntityType`, `Key`, `Property`, `Original`, `Current`, `Store`.

Errors (all derive from `ConcurrencyHelpersException` and expose a stable `Code`):

- `ConcurrencyExhaustedException`: every attempt conflicted; `Attempts` and the last `DbUpdateConcurrencyException` as inner exception.
- `MergeConflictException`: both sides changed one column; carries a `ConflictReport`.
- `EntityDeletedException`: a row was deleted by another context; not retried.
- `ArgumentNullException` and `ArgumentOutOfRangeException`: null delegates or invalid options.
- `OperationCanceledException`: the token was cancelled, including during delays.

Limits: only `DbUpdateConcurrencyException` is retried; any other exception reaches the caller on the first attempt. Messages contain names and keys only; column values are on the exception properties.

## Why not EF Core's own retry?

EF Core's execution strategies retry transient connection failures, not optimistic-concurrency conflicts, and they do not merge column changes. This library targets only concurrency conflicts and makes the resolution explicit.

## Security

See [docs/SECURITY.md](docs/SECURITY.md) for the threat model and limits.

## How to verify

```
dotnet restore Library.sln --locked-mode
dotnet test Library.sln
dotnet run --project scripts/Check --
```

Tests use a real SQLite database in memory with an open connection and need no network.
