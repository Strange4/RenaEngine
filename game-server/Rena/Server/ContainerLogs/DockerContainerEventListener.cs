using System.Globalization;
using System.Text;
using System.Threading.Channels;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rena.Server.DockerManager;
using Rena.Utility;

namespace Rena.Server.ContainerLogs;

internal sealed record ContainerFailureEvent(string ContainerId, int ParticipantId, string RunId, string FailureReason, DateTimeOffset? FailedAt);

internal sealed class DockerContainerEventListener(
    DockerClient dockerClient,
    IDockerService dockerService,
    IContainerFailureLogStore logStore,
    IHostEnvironment environment,
    ILogger<DockerContainerEventListener> logger
) : BackgroundService
{
    public const string ParticipantIdLabel = "rena.participant-id";
    public const string RunIdLabel = "rena.run-id";

    private static readonly IDictionary<string, IDictionary<string, bool>> EventFilters = new Dictionary<string, IDictionary<string, bool>>
    {
        ["type"] = new Dictionary<string, bool> { ["container"] = true },
        ["event"] = new Dictionary<string, bool> { ["die"] = true, ["health_status: unhealthy"] = true },
        ["label"] = new Dictionary<string, bool> { [ParticipantIdLabel] = true },
    };

    private static readonly IDictionary<string, IDictionary<string, bool>> TrackedContainerFilters = new Dictionary<string, IDictionary<string, bool>>
    {
        ["label"] = new Dictionary<string, bool> { [ParticipantIdLabel] = true },
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (environment.IsEnvironment("Testing"))
        {
            return;
        }

        int retryDelaySeconds = 1;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await this.RunEventStreamAsync(stoppingToken);
                logger.LogWarning("Docker event stream ended; reconnecting");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Docker container event monitoring failed; reconnecting");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(retryDelaySeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            retryDelaySeconds = Math.Min(retryDelaySeconds * 2, 30);
        }
    }

    private async Task RunEventStreamAsync(CancellationToken stoppingToken)
    {
        using CancellationTokenSource session = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        Channel<Message> channel = Channel.CreateUnbounded<Message>();
        CallbackProgress<Message> progress = new(message => channel.Writer.TryWrite(message));

        async Task MonitorAsync()
        {
            try
            {
                await dockerClient.System.MonitorEventsAsync(new ContainerEventsParameters { Filters = EventFilters }, progress, session.Token);
            }
            finally
            {
                channel.Writer.TryComplete();
            }
        }

        Task monitorTask = MonitorAsync();
        Task captureTask = this.CaptureEventsAsync(channel.Reader, session.Token);
        await Task.WhenAny(monitorTask, captureTask);
        await session.CancelAsync();
        await Task.WhenAll(monitorTask, captureTask);
    }

    private async Task CaptureEventsAsync(ChannelReader<Message> events, CancellationToken cancellationToken)
    {
        await this.ReconcileTrackedContainersAsync(cancellationToken);

        await foreach (Message message in events.ReadAllAsync(cancellationToken))
        {
            try
            {
                await this.CaptureFailureEventAsync(message, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to capture logs for Docker container event {ContainerId}", message.Actor?.ID);
            }
        }
    }

    private async Task ReconcileTrackedContainersAsync(CancellationToken cancellationToken)
    {
        IList<ContainerListResponse> containers = await dockerClient.Containers.ListContainersAsync(
            new ContainersListParameters { All = true, Filters = TrackedContainerFilters },
            cancellationToken
        );

        foreach (ContainerListResponse container in containers)
        {
            if (!TryGetParticipant(container.Labels, out int participantId, out string runId))
            {
                continue;
            }

            Result<Rena.Server.DockerManager.ContainerStatus> status = await dockerService.GetContainerStatusAsync(container.ID);
            if (!status.IsSuccess)
            {
                continue;
            }

            bool unhealthy = string.Equals(status.Value!.HealthStatus, "unhealthy", StringComparison.OrdinalIgnoreCase);
            bool failed = status.Value.Status is ContainerRunStatus.Failed or ContainerRunStatus.Dead;
            if (!unhealthy && !failed)
            {
                continue;
            }

            if (await logStore.ContainsAsync(participantId, container.ID, cancellationToken))
            {
                continue;
            }

            string reason = unhealthy
                ? "Container healthcheck reported unhealthy"
                : $"Container exited with code {status.Value.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}";
            try
            {
                await this.CaptureFailureAsync(container.ID, participantId, runId, reason, status.Value.FinishedAt, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to reconcile logs for Docker container {ContainerId}", container.ID);
            }
        }
    }

    private async Task CaptureFailureEventAsync(Message message, CancellationToken cancellationToken)
    {
        IDictionary<string, string>? attributes = message.Actor?.Attributes;
        if (
            !TryParseFailureEvent(message.Type, message.Action, message.Actor?.ID, attributes, message.Time, out ContainerFailureEvent? failureEvent)
            || failureEvent is null
        )
        {
            return;
        }

        await this.CaptureFailureAsync(
            failureEvent.ContainerId,
            failureEvent.ParticipantId,
            failureEvent.RunId,
            failureEvent.FailureReason,
            failureEvent.FailedAt,
            cancellationToken
        );
    }

    internal static bool TryParseFailureEvent(
        string? type,
        string? action,
        string? containerId,
        IDictionary<string, string>? attributes,
        long eventTime,
        out ContainerFailureEvent? failureEvent
    )
    {
        failureEvent = null;
        if (
            !string.Equals(type, "container", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(containerId)
            || attributes is null
            || !TryGetParticipant(attributes, out int participantId, out string runId)
        )
        {
            return false;
        }

        string failureReason;
        if (string.Equals(action, "die", StringComparison.OrdinalIgnoreCase))
        {
            string exitCodeText = attributes.TryGetValue("exitCode", out string? value) ? value : string.Empty;
            if (long.TryParse(exitCodeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long exitCode) && exitCode == 0)
            {
                return false;
            }

            failureReason = long.TryParse(exitCodeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out exitCode)
                ? $"Container exited with code {exitCode.ToString(CultureInfo.InvariantCulture)}"
                : "Container exited with an unknown code";
        }
        else if (
            action is not null
            && action.StartsWith("health_status", StringComparison.OrdinalIgnoreCase)
            && action.Contains("unhealthy", StringComparison.OrdinalIgnoreCase)
        )
        {
            failureReason = "Container healthcheck reported unhealthy";
        }
        else
        {
            return false;
        }

        failureEvent = new ContainerFailureEvent(
            containerId,
            participantId,
            runId,
            failureReason,
            eventTime > 0 ? DateTimeOffset.FromUnixTimeSeconds(eventTime) : null
        );
        return true;
    }

    private async Task CaptureFailureAsync(
        string containerId,
        int participantId,
        string runId,
        string reason,
        DateTimeOffset? failedAt,
        CancellationToken cancellationToken
    )
    {
        MultiplexedStream logsStream = await this.GetContainerLogsWithRetryAsync(containerId, cancellationToken);
        using (logsStream)
        {
            (string stdout, string stderr, bool truncated) = await ReadLogsAsync(logsStream, cancellationToken);
            await logStore.SaveAsync(
                new ContainerFailureLog(containerId, runId, participantId, failedAt ?? DateTimeOffset.UtcNow, reason, stdout, stderr, truncated),
                cancellationToken
            );
        }

        logger.LogInformation("Saved failure logs for participant {ParticipantId}, container {ContainerId}", participantId, containerId);
    }

    private async Task<MultiplexedStream> GetContainerLogsWithRetryAsync(string containerId, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            Result<MultiplexedStream> result = await dockerService.GetContainerLogsAsync(containerId);
            if (result.IsSuccess)
            {
                return result.Value!;
            }

            Exception exception = result.Exception ?? new InvalidOperationException($"Could not retrieve logs for container {containerId}");
            if (attempt == 3)
            {
                throw exception;
            }

            logger.LogWarning(exception, "Could not retrieve logs for container {ContainerId}; retrying", containerId);
            await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), cancellationToken);
        }

        throw new InvalidOperationException($"Could not retrieve logs for container {containerId}");
    }

    private static async Task<(string Stdout, string Stderr, bool Truncated)> ReadLogsAsync(
        MultiplexedStream logsStream,
        CancellationToken cancellationToken
    )
    {
        const int maximumBytesPerStream = 1_048_576;
        byte[] buffer = new byte[8192];
        using MemoryStream stdout = new();
        using MemoryStream stderr = new();
        bool truncated = false;

        while (true)
        {
            MultiplexedStream.ReadResult result = await logsStream.ReadOutputAsync(buffer, 0, buffer.Length, cancellationToken);
            if (result.EOF)
            {
                break;
            }

            MemoryStream? destination = result.Target switch
            {
                MultiplexedStream.TargetStream.StandardOut => stdout,
                MultiplexedStream.TargetStream.StandardError => stderr,
                _ => null,
            };
            if (destination is null)
            {
                continue;
            }

            int remaining = maximumBytesPerStream - (int)destination.Length;
            int bytesToSave = Math.Min(remaining, result.Count);
            if (bytesToSave > 0)
            {
                destination.Write(buffer, 0, bytesToSave);
            }
            if (bytesToSave < result.Count)
            {
                truncated = true;
            }
        }

        return (Encoding.UTF8.GetString(stdout.ToArray()), Encoding.UTF8.GetString(stderr.ToArray()), truncated);
    }

    private static bool TryGetParticipant(IDictionary<string, string>? labels, out int participantId, out string runId)
    {
        participantId = 0;
        runId = string.Empty;
        if (
            labels is null
            || !labels.TryGetValue(ParticipantIdLabel, out string? participantIdText)
            || !int.TryParse(participantIdText, NumberStyles.None, CultureInfo.InvariantCulture, out participantId)
            || participantId < 1
            || !labels.TryGetValue(RunIdLabel, out string? runIdText)
        )
        {
            return false;
        }

        runId = runIdText;
        return true;
    }

    private sealed class CallbackProgress<T>(Action<T> callback) : IProgress<T>
    {
        public void Report(T value) => callback(value);
    }
}
