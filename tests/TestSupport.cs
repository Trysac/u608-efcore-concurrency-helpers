using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreConcurrencyHelpers.Tests;

internal sealed class Product
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Price { get; set; }
}

internal sealed class ShopContext(SqliteConnection connection) : DbContext
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.Property(p => p.Name).IsConcurrencyToken();
        product.Property(p => p.Price).IsConcurrencyToken();
    }
}

internal sealed class TestDb : IDisposable
{
    public TestDb()
    {
        Connection = new SqliteConnection("DataSource=:memory:");
        Connection.Open();
        using var context = NewContext();
        context.Database.EnsureCreated();
        context.Products.Add(new Product { Id = 1, Name = "Widget", Price = 100 });
        context.SaveChanges();
    }

    public SqliteConnection Connection { get; }

    public ShopContext NewContext() => new(Connection);

    public async Task SetNameAsync(string name)
    {
        await using var context = NewContext();
        await context.Products.Where(p => p.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, name));
    }

    public async Task SetPriceAsync(int price)
    {
        await using var context = NewContext();
        await context.Products.Where(p => p.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(p => p.Price, price));
    }

    public async Task DeleteAsync()
    {
        await using var context = NewContext();
        await context.Products.Where(p => p.Id == 1).ExecuteDeleteAsync();
    }

    public async Task<Product> ReadAsync()
    {
        await using var context = NewContext();
        return await context.Products.AsNoTracking().SingleAsync(p => p.Id == 1);
    }

    public void Dispose() => Connection.Dispose();
}

internal sealed class NoopTimer : ITimer
{
    public bool Change(TimeSpan dueTime, TimeSpan period) => true;

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class ManualTimeProvider : TimeProvider
{
    public List<TimeSpan> Delays { get; } = [];

    public bool Fire { get; set; } = true;

    public Action? OnTimer { get; set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Add(dueTime);
        OnTimer?.Invoke();
        if (Fire)
        {
            callback(state);
        }
        return new NoopTimer();
    }
}
