using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreConcurrencyHelpers.Tests;

public sealed class ConcurrencyRunnerTests
{
    private static readonly TimeSpan[] ExpectedDelays = [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100)];

    private static readonly RetryOptions NoDelay = new() { BaseDelay = TimeSpan.Zero };

    private static Task<ConcurrencyResult<int>> RunAsync(
        TestDb db,
        RetryOptions options,
        Func<int, Task> interfere,
        Action<Product> edit,
        List<ShopContext>? seen = null,
        CancellationToken ct = default)
    {
        var calls = 0;
        return ConcurrencyRunner.ExecuteAsync<ShopContext, int>(
            () =>
            {
                var context = db.NewContext();
                seen?.Add(context);
                return context;
            },
            async (context, token) =>
            {
                var product = await context.Products.SingleAsync(p => p.Id == 1, token);
                calls++;
                await interfere(calls);
                edit(product);
                return calls;
            },
            options,
            ct);
    }

    private static Task Never(int call) => Task.CompletedTask;

    [Fact(DisplayName = "each attempt gets a new context")]
    public async Task EachAttemptGetsANewContext()
    {
        using var db = new TestDb();
        var seen = new List<ShopContext>();
        var result = await RunAsync(db, NoDelay, c => c == 1 ? db.SetNameAsync("Other") : Task.CompletedTask, p => p.Name = "Mine", seen);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(2, result.Value);
        Assert.Equal(2, seen.Count);
        Assert.NotSame(seen[0], seen[1]);
        Assert.Equal("Mine", (await db.ReadAsync()).Name);
    }

    [Fact]
    public async Task SucceedsOnFirstAttemptWithoutConflict()
    {
        using var db = new TestDb();
        var result = await RunAsync(db, NoDelay, Never, p => p.Price = 5);
        Assert.Equal(1, result.Attempts);
        Assert.Equal(5, (await db.ReadAsync()).Price);
    }

    [Fact]
    public async Task ExhaustsAfterMaxAttemptsWithExponentialDelays()
    {
        using var db = new TestDb();
        var clock = new ManualTimeProvider();
        var options = new RetryOptions { MaxAttempts = 3, BaseDelay = TimeSpan.FromMilliseconds(50), Jitter = 0, TimeProvider = clock };
        var error = await Assert.ThrowsAsync<ConcurrencyExhaustedException>(
            () => RunAsync(db, options, c => db.SetNameAsync("Other" + c), p => p.Name = "Mine"));
        Assert.Equal(3, error.Attempts);
        Assert.Equal("concurrency_exhausted", error.Code);
        Assert.IsType<DbUpdateConcurrencyException>(error.InnerException);
        Assert.Equal(ExpectedDelays, clock.Delays);
    }

    [Fact]
    public async Task ClientWinsKeepsLocalValue()
    {
        using var db = new TestDb();
        var result = await RunAsync(db, new RetryOptions { Strategy = ResolveStrategy.ClientWins }, c => db.SetNameAsync("Other"), p => p.Name = "Mine");
        Assert.Equal(1, result.Attempts);
        Assert.Equal("Mine", (await db.ReadAsync()).Name);
    }

    [Fact]
    public async Task StoreWinsKeepsDatabaseValue()
    {
        using var db = new TestDb();
        var result = await RunAsync(db, new RetryOptions { Strategy = ResolveStrategy.StoreWins }, c => db.SetNameAsync("Other"), p => p.Name = "Mine");
        Assert.Equal(1, result.Attempts);
        Assert.Equal("Other", (await db.ReadAsync()).Name);
    }

    [Fact]
    public async Task MergeKeepsChangesToDifferentColumns()
    {
        using var db = new TestDb();
        var result = await RunAsync(db, new RetryOptions { Strategy = ResolveStrategy.Merge }, c => db.SetPriceAsync(999), p => p.Name = "Mine");
        Assert.Equal(1, result.Attempts);
        var row = await db.ReadAsync();
        Assert.Equal("Mine", row.Name);
        Assert.Equal(999, row.Price);
    }

    [Fact]
    public async Task MergeRejectsChangesToTheSameColumn()
    {
        using var db = new TestDb();
        var error = await Assert.ThrowsAsync<MergeConflictException>(
            () => RunAsync(db, new RetryOptions { Strategy = ResolveStrategy.Merge }, c => db.SetNameAsync("Other"), p => p.Name = "Mine"));
        Assert.Equal("Name", error.Property);
        Assert.Equal<object?>("Widget", error.Original);
        Assert.Equal<object?>("Mine", error.Current);
        Assert.Equal<object?>("Other", error.Store);
        Assert.Equal("merge_conflict", error.Code);
        Assert.Equal("Product", error.Report.EntityType);
        Assert.Equal("Id=1", error.Report.Key);
    }

    [Fact]
    public void MergeConflictExceptionRequiresAReport()
    {
        Assert.Throws<ArgumentNullException>(() => new MergeConflictException(null!));
    }

    [Theory]
    [InlineData(ResolveStrategy.Retry)]
    [InlineData(ResolveStrategy.Merge)]
    [InlineData(ResolveStrategy.ClientWins)]
    public async Task DeletedRowIsNotRetried(ResolveStrategy strategy)
    {
        using var db = new TestDb();
        var seen = new List<ShopContext>();
        var error = await Assert.ThrowsAsync<EntityDeletedException>(
            () => RunAsync(db, new RetryOptions { Strategy = strategy, BaseDelay = TimeSpan.Zero }, c => db.DeleteAsync(), p => p.Name = "Mine", seen));
        Assert.Equal("Id=1", error.Key);
        Assert.Equal("Product", error.EntityType);
        Assert.Equal("entity_deleted", error.Code);
        Assert.Single(seen);
    }

    [Fact]
    public async Task CancellationDuringDelayStopsRetrying()
    {
        using var db = new TestDb();
        using var cts = new CancellationTokenSource();
        var clock = new ManualTimeProvider { Fire = false, OnTimer = cts.Cancel };
        var seen = new List<ShopContext>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RunAsync(db, new RetryOptions { TimeProvider = clock }, c => db.SetNameAsync("Other" + c), p => p.Name = "Mine", seen, cts.Token));
        Assert.Single(seen);
    }

    [Fact]
    public async Task CancellationWhileDelayIsPendingStopsRetrying()
    {
        using var db = new TestDb();
        using var cts = new CancellationTokenSource();
        var clock = new ManualTimeProvider { Fire = false };
        var seen = new List<ShopContext>();
        var task = RunAsync(db, new RetryOptions { TimeProvider = clock }, c => db.SetNameAsync("Other" + c), p => p.Name = "Mine", seen, cts.Token);
        while (clock.Delays.Count == 0)
        {
            await Task.Delay(5);
        }
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Single(seen);
    }

    [Fact]
    public async Task AlreadyCancelledTokenStartsNothing()
    {
        using var db = new TestDb();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var seen = new List<ShopContext>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(db, NoDelay, Never, p => p.Name = "x", seen, cts.Token));
        Assert.Empty(seen);
    }

    [Fact]
    public async Task OtherExceptionsReachTheCallerOnAttemptOne()
    {
        using var db = new TestDb();
        var clock = new ManualTimeProvider();
        var seen = new List<ShopContext>();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(db, new RetryOptions { TimeProvider = clock }, Never, _ => throw new InvalidOperationException("boom"), seen));
        Assert.Equal("boom", error.Message);
        Assert.Single(seen);
        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task NullArgumentsAreRejected()
    {
        using var db = new TestDb();
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => ConcurrencyRunner.ExecuteAsync<ShopContext, int>(null!, (c, t) => Task.FromResult(1)));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => ConcurrencyRunner.ExecuteAsync<ShopContext, int>(db.NewContext, null!));
    }

    [Fact]
    public async Task InvalidOptionsAreRejectedBeforeAnyAttempt()
    {
        using var db = new TestDb();
        var seen = new List<ShopContext>();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RunAsync(db, new RetryOptions { MaxAttempts = 0 }, Never, p => p.Name = "x", seen));
        Assert.Empty(seen);
    }
}
