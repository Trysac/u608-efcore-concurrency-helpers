# Testing

## Running

```sh
dotnet test Library.sln                # xUnit and FsCheck tests
dotnet run --project scripts/Check --  # every gate, as CI and the factory run it
```

## Existing test files

- `tests/ConcurrencyRunnerTests.cs`: tests of `ConcurrencyRunner.ExecuteAsync` against a real SQLite in-memory database with an open connection (no EF in-memory provider).
- `tests/RetryOptionsTests.cs`: tests of `RetryOptions` validation and defaults.
- `tests/TestSupport.cs`: shared helpers for the test project.

The test project is `tests/Library.Tests.csproj` (namespace `Trysac.EfcoreConcurrencyHelpers.Tests`). The test assembly references `Microsoft.EntityFrameworkCore.Sqlite` for the SQLite database and FsCheck with xUnit.

## Policy

- Tests exercise the public API and assert returned values, thrown exceptions and their messages.
- Tests use no network and no wall clock; delays are driven by an injected `TimeProvider`.
- Coverage is measured with coverlet; the gate in `scripts/Check` fails below the configured threshold.

## Layout

Tests live in `tests/`. Fixtures, if any, go in `tests/fixtures/` and are copied next to the test assembly (read them from `AppContext.BaseDirectory`).
