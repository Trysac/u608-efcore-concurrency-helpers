using Xunit;

namespace Trysac.EfcoreConcurrencyHelpers.Tests;

public sealed class RetryOptionsTests
{
    [Fact]
    public void DefaultsAreValid()
    {
        var options = new RetryOptions();
        options.Validate();
        Assert.Equal(3, options.MaxAttempts);
        Assert.Equal(ResolveStrategy.Retry, options.Strategy);
    }

    [Fact]
    public void RejectsOutOfRangeValues()
    {
        var invalid = new[]
        {
            new RetryOptions { MaxAttempts = 0 },
            new RetryOptions { MaxAttempts = 101 },
            new RetryOptions { BaseDelay = TimeSpan.FromMilliseconds(-1) },
            new RetryOptions { MaxDelay = TimeSpan.FromMilliseconds(-1) },
            new RetryOptions { Jitter = 1.5 },
            new RetryOptions { Jitter = -0.1 },
            new RetryOptions { Jitter = double.NaN },
        };
        foreach (var options in invalid)
        {
            Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        }
    }

    [Fact]
    public void DelayDoublesWithoutJitter()
    {
        var options = new RetryOptions { BaseDelay = TimeSpan.FromMilliseconds(50), Jitter = 0 };
        Assert.Equal(TimeSpan.FromMilliseconds(50), options.DelayFor(1));
        Assert.Equal(TimeSpan.FromMilliseconds(100), options.DelayFor(2));
        Assert.Equal(TimeSpan.FromMilliseconds(200), options.DelayFor(3));
    }

    [Fact]
    public void JitterAddsAFractionOfTheDelay()
    {
        var options = new RetryOptions { BaseDelay = TimeSpan.FromMilliseconds(100), Jitter = 0.2, RandomSource = () => 0.5 };
        Assert.Equal(TimeSpan.FromMilliseconds(110), options.DelayFor(1));
    }

    [Fact]
    public void DelayIsCappedAtMaxDelay()
    {
        var options = new RetryOptions { BaseDelay = TimeSpan.FromMilliseconds(50), MaxDelay = TimeSpan.FromMilliseconds(60), Jitter = 0 };
        Assert.Equal(TimeSpan.FromMilliseconds(60), options.DelayFor(3));
    }

    [Fact]
    public void DefaultRandomSourceIsInUnitRange()
    {
        var value = new RetryOptions().RandomSource();
        Assert.InRange(value, 0.0, 0.999999999);
    }

    [Fact]
    public void LongNamesAreClippedInMessages()
    {
        var error = new EntityDeletedException(new string('a', 500), "Id=1");
        Assert.True(error.Message.Length < 200);
        Assert.Equal(500, error.EntityType.Length);
    }
}
