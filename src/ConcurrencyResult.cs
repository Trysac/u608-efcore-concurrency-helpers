namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>The outcome of a successful run.</summary>
/// <typeparam name="T">Type returned by the operation.</typeparam>
/// <param name="Value">The value returned by the operation.</param>
/// <param name="Attempts">The number of attempts used, starting at 1.</param>
public sealed record ConcurrencyResult<T>(T Value, int Attempts);
