// AI contribution: 50% or more AI-generated
using Rena.Utility;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public sealed class RetrySupportTests
{
    [Test]
    public async Task RetryAsync_TaskUsesThreeRetriesByDefault()
    {
        int attempts = 0;

        await RetrySupport.RetryAsync(() =>
        {
            attempts++;
            return attempts < 4 ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
        });

        Assert.That(attempts, Is.EqualTo(4));
    }

    [Test]
    public async Task RetryAsync_GenericTaskReturnsSuccessfulResultAfterRetry()
    {
        int attempts = 0;

        int result = await RetrySupport.RetryAsync(
            () =>
            {
                attempts++;
                return attempts == 1 ? Task.FromException<int>(new InvalidOperationException()) : Task.FromResult(42);
            },
            retryCount: 1,
            timeoutPerAttempt: TimeSpan.FromSeconds(1)
        );

        Assert.That(result, Is.EqualTo(42));
        Assert.That(attempts, Is.EqualTo(2));
    }

    [Test]
    public void RetryAsync_ThrowsLastFailureAfterAllAttempts()
    {
        int attempts = 0;
        var finalException = new InvalidOperationException("last failure");

        var thrown = Assert.ThrowsAsync<InvalidOperationException>(() =>
            RetrySupport.RetryAsync(
                () =>
                {
                    attempts++;
                    return Task.FromException(attempts == 3 ? finalException : new InvalidOperationException());
                },
                retryCount: 2,
                timeoutPerAttempt: TimeSpan.FromSeconds(1)
            )
        );

        Assert.That(thrown, Is.SameAs(finalException));
        Assert.That(attempts, Is.EqualTo(3));
    }

    [Test]
    public async Task RetryAsync_TimesOutAnAttemptCancelsItAndRetries()
    {
        int attempts = 0;
        CancellationToken timedOutAttemptToken = default;

        int result = await RetrySupport.RetryAsync(
            async cancellationToken =>
            {
                attempts++;
                if (attempts == 1)
                {
                    timedOutAttemptToken = cancellationToken;
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }

                return 7;
            },
            retryCount: 1,
            timeoutPerAttempt: TimeSpan.FromMilliseconds(20)
        );

        Assert.That(result, Is.EqualTo(7));
        Assert.That(attempts, Is.EqualTo(2));
        Assert.That(timedOutAttemptToken.IsCancellationRequested, Is.True);
    }

    [Test]
    public void RetryAsync_ThrowsTimeoutAfterTheFinalTimedOutAttempt()
    {
        CancellationToken attemptToken = default;

        var thrown = Assert.ThrowsAsync<TimeoutException>(() =>
            RetrySupport.RetryAsync(
                cancellationToken =>
                {
                    attemptToken = cancellationToken;
                    return Task.Delay(Timeout.Infinite, cancellationToken);
                },
                retryCount: 0,
                timeoutPerAttempt: TimeSpan.FromMilliseconds(20)
            )
        );

        Assert.That(thrown!.Message, Does.Contain("after 1 attempts"));
        Assert.That(attemptToken.IsCancellationRequested, Is.True);
    }

    [Test]
    public void RetryAsync_ThrowsTimeoutAfterFinalAttemptFollowingARetry()
    {
        int attempts = 0;

        var thrown = Assert.ThrowsAsync<TimeoutException>(() =>
            RetrySupport.RetryAsync(
                async cancellationToken =>
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        throw new InvalidOperationException();
                    }

                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    return 0;
                },
                retryCount: 1,
                timeoutPerAttempt: TimeSpan.FromMilliseconds(20)
            )
        );

        Assert.That(thrown!.Message, Does.Contain("after 2 attempts"));
        Assert.That(attempts, Is.EqualTo(2));
    }

    [Test]
    public void RetryAsync_CancellationDuringBackoffPreventsAnotherAttempt()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(20));
        int attempts = 0;

        Assert.CatchAsync<OperationCanceledException>(() =>
            RetrySupport.RetryAsync(
                () =>
                {
                    attempts++;
                    return Task.FromException(new InvalidOperationException());
                },
                retryCount: 1,
                cancellationToken: cancellation.Token
            )
        );

        Assert.That(attempts, Is.EqualTo(1));
    }

    [Test]
    public void RetryAsync_DoesNotRetryWhenCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        int attempts = 0;

        var thrown = Assert.CatchAsync<OperationCanceledException>(() =>
            RetrySupport.RetryAsync(
                cancellationToken =>
                {
                    attempts++;
                    cancellation.Cancel();
                    return Task.Delay(Timeout.Infinite, cancellationToken);
                },
                retryCount: 3,
                timeoutPerAttempt: TimeSpan.FromSeconds(1),
                cancellationToken: cancellation.Token
            )
        );

        Assert.That(thrown, Is.Not.Null);
        Assert.That(attempts, Is.EqualTo(1));
    }

    [Test]
    public void RetryAsync_ThrowsIfCallerWasAlreadyCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        int attempts = 0;

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            RetrySupport.RetryAsync(
                () =>
                {
                    attempts++;
                    return Task.CompletedTask;
                },
                cancellationToken: cancellation.Token
            )
        );

        Assert.That(attempts, Is.Zero);
    }

    [Test]
    public void RetryAsync_RejectsNullOperations()
    {
        Assert.Throws<ArgumentNullException>(() => RetrySupport.RetryAsync((Func<Task>)null!));
        Assert.Throws<ArgumentNullException>(() => RetrySupport.RetryAsync((Func<CancellationToken, Task>)null!));
        Assert.Throws<ArgumentNullException>(() => RetrySupport.RetryAsync((Func<Task<int>>)null!));
        Assert.Throws<ArgumentNullException>(() => RetrySupport.RetryAsync((Func<CancellationToken, Task<int>>)null!));
    }

    [Test]
    public void RetryAsync_RejectsInvalidRetryCountAndTimeout()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RetrySupport.RetryAsync(() => Task.CompletedTask, retryCount: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RetrySupport.RetryAsync(() => Task.CompletedTask, timeoutPerAttempt: TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RetrySupport.RetryAsync(() => Task.CompletedTask, timeoutPerAttempt: TimeSpan.FromTicks(-1))
        );
    }

    [Test]
    public void DefaultTimeoutPerAttempt_IsThirtySeconds()
    {
        Assert.That(RetrySupport.DefaultRetryCount, Is.EqualTo(3));
        Assert.That(RetrySupport.DefaultTimeoutPerAttempt, Is.EqualTo(TimeSpan.FromSeconds(30)));
    }
}
