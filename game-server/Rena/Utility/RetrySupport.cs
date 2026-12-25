// AI contribution: No substantial AI-generated code
namespace Rena.Utility;

public static class RetrySupport
{
    public const int DefaultRetryCount = 3;
    public static readonly TimeSpan DefaultTimeoutPerAttempt = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MaximumRetryDelay = TimeSpan.FromSeconds(2);

    public static Task RetryAsync(
        Func<Task> operation,
        int retryCount = DefaultRetryCount,
        TimeSpan? timeoutPerAttempt = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(operation);
        return RetryAsync(_ => operation(), retryCount, timeoutPerAttempt, cancellationToken);
    }

    public static Task RetryAsync(
        Func<CancellationToken, Task> operation,
        int retryCount = DefaultRetryCount,
        TimeSpan? timeoutPerAttempt = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(operation);
        TimeSpan timeout = GetTimeout(retryCount, timeoutPerAttempt);
        return RetryCoreAsync(
            async attemptToken =>
            {
                await operation(attemptToken);
                return true;
            },
            retryCount,
            timeout,
            cancellationToken
        );
    }

    public static Task<T> RetryAsync<T>(
        Func<Task<T>> operation,
        int retryCount = DefaultRetryCount,
        TimeSpan? timeoutPerAttempt = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(operation);
        return RetryAsync(_ => operation(), retryCount, timeoutPerAttempt, cancellationToken);
    }

    public static Task<T> RetryAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        int retryCount = DefaultRetryCount,
        TimeSpan? timeoutPerAttempt = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(operation);
        TimeSpan timeout = GetTimeout(retryCount, timeoutPerAttempt);
        return RetryCoreAsync(operation, retryCount, timeout, cancellationToken);
    }

    private static async Task<T> RetryCoreAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        int retryCount,
        TimeSpan timeoutPerAttempt,
        CancellationToken cancellationToken
    )
    {
        int retries = 0;
        TimeSpan retryDelay = InitialRetryDelay;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                return await ExecuteAttemptAsync(operation, timeoutPerAttempt, cancellationToken);
            }
            catch (TimeoutException ex) when (retries == retryCount)
            {
                throw new TimeoutException($"The operation timed out after {retryCount + 1} attempts.", ex);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested && retries < retryCount)
            {
                retries++;
                await Task.Delay(retryDelay, cancellationToken);
                retryDelay = TimeSpan.FromMilliseconds(Math.Min(retryDelay.TotalMilliseconds * 2, MaximumRetryDelay.TotalMilliseconds));
            }
        }
    }

    private static async Task<T> ExecuteAttemptAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        TimeSpan timeoutPerAttempt,
        CancellationToken cancellationToken
    )
    {
        using var attemptCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            return await operation(attemptCancellation.Token).WaitAsync(timeoutPerAttempt, cancellationToken);
        }
        catch (TimeoutException)
        {
            await attemptCancellation.CancelAsync();
            throw;
        }
    }

    private static TimeSpan GetTimeout(int retryCount, TimeSpan? timeoutPerAttempt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retryCount);
        TimeSpan timeout = timeoutPerAttempt ?? DefaultTimeoutPerAttempt;
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutPerAttempt), "The timeout per attempt must be greater than zero.");
        }

        return timeout;
    }
}
