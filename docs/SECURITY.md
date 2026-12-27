# Security notes

## Threat model

`Trysac.EfcoreConcurrencyHelpers` is a library without its own I/O; database access is performed by the caller's `DbContext`.

Defended:

- **Unbounded retry**: `MaxAttempts` is limited to 1 to 100 and invalid options throw `ArgumentOutOfRangeException`.
- **Unretried failures**: only `DbUpdateConcurrencyException` is retried; other exceptions reach the caller at once.
- **Silent data overwrite**: `Merge` throws `MergeConflictException` when both sides changed one column instead of picking a side.
- **Leaking values in logs**: messages carry names and keys only; column values are on exception properties.
- **Supply chain**: runtime dependency is EF Core relational only; packages are pinned in lock files restored in locked mode; OSV-Scanner and `dotnet list package --vulnerable` run in the gates; Dependabot updates weekly.
- **Leaked secrets**: `gitleaks` runs locally and in CI; `.env` files are git-ignored.

Not defended:

- Cancellation or timing is not a security boundary; delays use the injected `TimeProvider`.
- The library does not authenticate or authorise callers; the factory and operation decide what the context can access.
- Connection strings and credentials are the caller's responsibility; the library never stores them.
- Lost updates are not prevented if the entity has no concurrency token; EF Core cannot detect them then.
- Retries for network or transient connection failures are not performed.
- `StoreWins` and `ClientWins` overwrite data by design; the caller must choose them knowingly.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
