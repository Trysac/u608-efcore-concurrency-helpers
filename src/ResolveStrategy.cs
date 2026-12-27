namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>How a concurrency conflict is handled.</summary>
public enum ResolveStrategy
{
    /// <summary>Do not resolve: dispose the context, wait and run the whole operation again on a new context.</summary>
    Retry = 0,

    /// <summary>Keep the local values and overwrite the database values.</summary>
    ClientWins = 1,

    /// <summary>Discard the local values and keep the database values.</summary>
    StoreWins = 2,

    /// <summary>Keep both sides when they changed different columns; throw <see cref="MergeConflictException"/> otherwise.</summary>
    Merge = 3,
}
