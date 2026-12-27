using System.Security.Cryptography;

namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>Options of <see cref="ConcurrencyRunner"/>.</summary>
public sealed record RetryOptions
{
    /// <summary>Gets the maximum number of attempts, 1 to 100 (default 3).</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Gets the delay before the second attempt; it doubles for each further attempt (default 50 ms).</summary>
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>Gets the upper bound of any delay (default 30 s).</summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets the jitter fraction from 0 to 1; a delay grows by up to this fraction (default 0.2).</summary>
    public double Jitter { get; init; } = 0.2;

    /// <summary>Gets the conflict strategy (default <see cref="ResolveStrategy.Retry"/>).</summary>
    public ResolveStrategy Strategy { get; init; } = ResolveStrategy.Retry;

    /// <summary>Gets the clock used for delays.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Gets the source of numbers in [0, 1) for the jitter.</summary>
    public Func<double> RandomSource { get; init; } = DefaultRandom;

    /// <summary>Checks the options.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range.</exception>
    public void Validate()
    {
        if (MaxAttempts < 1 || MaxAttempts > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxAttempts), "MaxAttempts must be between 1 and 100.");
        }
        if (BaseDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseDelay), "BaseDelay must not be negative.");
        }
        if (MaxDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxDelay), "MaxDelay must not be negative.");
        }
        if (!(Jitter >= 0 && Jitter <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(Jitter), "Jitter must be between 0 and 1.");
        }
    }

    /// <summary>Computes the delay to wait after a failed attempt.</summary>
    /// <param name="attempt">The attempt that just failed, starting at 1.</param>
    /// <returns>BaseDelay * 2^(attempt-1) plus jitter, capped at MaxDelay.</returns>
    public TimeSpan DelayFor(int attempt)
    {
        var exponential = BaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
        var jittered = exponential * (1 + (Jitter * RandomSource()));
        return TimeSpan.FromMilliseconds(Math.Min(jittered, MaxDelay.TotalMilliseconds));
    }

    private static double DefaultRandom() => RandomNumberGenerator.GetInt32(0, 1_000_000) / 1_000_000.0;
}
