using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>Base class of every error of this library.</summary>
public abstract class ConcurrencyHelpersException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="code">Stable machine-readable code.</param>
    /// <param name="message">Human-readable message.</param>
    /// <param name="innerException">Optional cause.</param>
    protected ConcurrencyHelpersException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    /// <summary>Gets the stable machine-readable error code.</summary>
    public string Code { get; }
}

/// <summary>All attempts ended in a concurrency conflict.</summary>
public sealed class ConcurrencyExhaustedException : ConcurrencyHelpersException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="attempts">Number of attempts made.</param>
    /// <param name="last">The last conflict.</param>
    public ConcurrencyExhaustedException(int attempts, DbUpdateConcurrencyException last)
        : base("concurrency_exhausted", $"Concurrency conflict persisted after {attempts} attempts.", last)
    {
        Attempts = attempts;
    }

    /// <summary>Gets the number of attempts made.</summary>
    public int Attempts { get; }
}

/// <summary>Both sides changed the same column to different values.</summary>
public sealed class MergeConflictException : ConcurrencyHelpersException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="report">The conflict description.</param>
    public MergeConflictException(ConflictReport report)
        : base(
            "merge_conflict",
            $"Both sides changed property '{Limits.Clip(report?.Property ?? string.Empty)}' of '{Limits.Clip(report?.EntityType ?? string.Empty)}'.")
    {
        ArgumentNullException.ThrowIfNull(report);
        Report = report;
    }

    /// <summary>Gets the full conflict report.</summary>
    public ConflictReport Report { get; }

    /// <summary>Gets the conflicting property name.</summary>
    public string Property => Report.Property;

    /// <summary>Gets the value the local context loaded.</summary>
    public object? Original => Report.Original;

    /// <summary>Gets the value the local context wants to write.</summary>
    public object? Current => Report.Current;

    /// <summary>Gets the value in the database.</summary>
    public object? Store => Report.Store;
}

/// <summary>The row was deleted by another context; the operation is not retried.</summary>
public sealed class EntityDeletedException : ConcurrencyHelpersException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="entityType">CLR name of the entity type.</param>
    /// <param name="key">Primary key as text.</param>
    public EntityDeletedException(string entityType, string key)
        : base("entity_deleted", $"{Limits.Clip(entityType)} with key {Limits.Clip(key)} was deleted by another context.")
    {
        EntityType = entityType;
        Key = key;
    }

    /// <summary>Gets the entity type name.</summary>
    public string EntityType { get; }

    /// <summary>Gets the primary key as <c>Name=Value</c> pairs.</summary>
    public string Key { get; }
}
