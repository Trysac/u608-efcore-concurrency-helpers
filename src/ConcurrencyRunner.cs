using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>Runs an EF Core operation with bounded optimistic-concurrency retry.</summary>
public static class ConcurrencyRunner
{
    /// <summary>
    /// Runs <paramref name="operation"/> on a new context per attempt, then saves the changes.
    /// The operation must change tracked entities and must not call SaveChanges itself.
    /// </summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <typeparam name="TResult">The operation result type.</typeparam>
    /// <param name="factory">Creates a fresh context for each attempt; the runner disposes it.</param>
    /// <param name="operation">Changes the context and returns a value.</param>
    /// <param name="options">Retry options, or null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the run, including the delays.</param>
    /// <returns>The value and the number of attempts.</returns>
    /// <exception cref="ArgumentNullException">A delegate is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The options are invalid.</exception>
    /// <exception cref="ConcurrencyExhaustedException">Every attempt conflicted.</exception>
    /// <exception cref="MergeConflictException">Merge found both sides changed one column.</exception>
    /// <exception cref="EntityDeletedException">A row was deleted by another context.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static async Task<ConcurrencyResult<TResult>> ExecuteAsync<TContext, TResult>(
        Func<TContext> factory,
        Func<TContext, CancellationToken, Task<TResult>> operation,
        RetryOptions? options = null,
        CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(operation);
        var opts = options ?? new RetryOptions();
        opts.Validate();

        DbUpdateConcurrencyException? last = null;
        for (var attempt = 1; attempt <= opts.MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            {
                await using var context = factory();
                try
                {
                    var value = await operation(context, cancellationToken).ConfigureAwait(false);
                    await SaveAsync(context, opts.Strategy, cancellationToken).ConfigureAwait(false);
                    return new ConcurrencyResult<TResult>(value, attempt);
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    await ThrowIfDeletedAsync(ex, cancellationToken).ConfigureAwait(false);
                    last = ex;
                }
            }
            if (attempt < opts.MaxAttempts)
            {
                await DelayAsync(opts.DelayFor(attempt), opts.TimeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        throw new ConcurrencyExhaustedException(opts.MaxAttempts, last!);
    }

    private static async Task SaveAsync(DbContext context, ResolveStrategy strategy, CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex) when (strategy != ResolveStrategy.Retry)
        {
            await ResolveAsync(ex, strategy, ct).ConfigureAwait(false);
            await context.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    private static async Task ThrowIfDeletedAsync(DbUpdateConcurrencyException ex, CancellationToken ct)
    {
        foreach (var entry in ex.Entries)
        {
            if (await entry.GetDatabaseValuesAsync(ct).ConfigureAwait(false) is null)
            {
                throw Deleted(entry);
            }
        }
    }

    private static async Task ResolveAsync(DbUpdateConcurrencyException ex, ResolveStrategy strategy, CancellationToken ct)
    {
        foreach (var entry in ex.Entries)
        {
            var store = await entry.GetDatabaseValuesAsync(ct).ConfigureAwait(false) ?? throw Deleted(entry);
            if (strategy == ResolveStrategy.ClientWins)
            {
                entry.OriginalValues.SetValues(store);
            }
            else if (strategy == ResolveStrategy.StoreWins)
            {
                entry.OriginalValues.SetValues(store);
                entry.CurrentValues.SetValues(store);
                entry.State = EntityState.Unchanged;
            }
            else
            {
                Merge(entry, store);
            }
        }
    }

    private static void Merge(EntityEntry entry, PropertyValues store)
    {
        foreach (var property in entry.Metadata.GetProperties())
        {
            if (property.IsPrimaryKey())
            {
                continue;
            }
            var original = entry.OriginalValues[property];
            var current = entry.CurrentValues[property];
            var stored = store[property];
            var comparer = property.GetValueComparer();
            bool Same(object? a, object? b) => comparer is null ? object.Equals(a, b) : comparer.Equals(a, b);
            if (Same(original, current))
            {
                entry.CurrentValues[property] = stored;
            }
            else if (!Same(original, stored) && !Same(current, stored))
            {
                throw new MergeConflictException(
                    new ConflictReport(entry.Metadata.ClrType.Name, KeyOf(entry), property.Name, original, current, stored));
            }
        }
        entry.OriginalValues.SetValues(store);
    }

    private static EntityDeletedException Deleted(EntityEntry entry) =>
        new(entry.Metadata.ClrType.Name, KeyOf(entry));

    private static string KeyOf(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
        {
            return "(none)";
        }
        return string.Join(
            ", ",
            key.Properties.Select(p => p.Name + "=" + Convert.ToString(entry.Property(p.Name).CurrentValue, CultureInfo.InvariantCulture)));
    }

    private static async Task DelayAsync(TimeSpan delay, TimeProvider timeProvider, CancellationToken ct)
    {
        if (delay <= TimeSpan.Zero)
        {
            return;
        }
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = ct.Register(() => tcs.TrySetCanceled(ct));
        using var timer = timeProvider.CreateTimer(
            static state => ((TaskCompletionSource)state!).TrySetResult(),
            tcs,
            delay,
            Timeout.InfiniteTimeSpan);
        await tcs.Task.ConfigureAwait(false);
    }
}
