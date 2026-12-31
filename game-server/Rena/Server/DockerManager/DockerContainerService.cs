// AI contribution: No substantial AI-generated code
using Docker.DotNet;
using Docker.DotNet.Models;
using LanguageExt;
using LanguageExt.Common;
using Microsoft.Extensions.Logging;
using System.Globalization;
using static LanguageExt.Prelude;

namespace Rena.Server.DockerManager;

public enum ContainerRunStatus
{
    Created,
    Restarting,
    Running,
    Removing,
    Paused,
    Succeeded,
    Failed,
    Dead,
}

public sealed record ContainerStatus(ContainerRunStatus Status, long? ExitCode, string? HealthStatus = null, DateTimeOffset? FinishedAt = null);

public interface IDockerContainerService
{
    Task<Result<ContainerListResponse>> GetContainerByIdAsync(string id, bool isRunning = true);
    Task<Result<ContainerStatus>> GetContainerStatusAsync(string id);
    Task<Result<MultiplexedStream>> GetContainerLogsAsync(string id);

    Task<Result<CreateContainerResponse>> CreateContainerAsync(
        string imageId,
        string containerName,
        Option<CreateContainerParameters> parameters = default
    );

    Task<Result<Unit>> DeleteContainerAsync(string id, Option<ContainerRemoveParameters> parameters = default);

    Task<Result<Unit>> StartContainerAsync(string id, Option<ContainerStartParameters> parameters = default);
    Task<Result<Unit>> StopContainerAsync(string id);
}

public class DockerContainerService(IDockerClient dockerClient, ILogger logger) : AbstractDockerService(dockerClient, logger), IDockerContainerService
{
    public async Task<Result<CreateContainerResponse>> CreateContainerAsync(
        string imageId,
        string containerName,
        Option<CreateContainerParameters> parameters = default
    )
    {
        try
        {
            var createParams = parameters.IfNone(new CreateContainerParameters());
            createParams.Image = imageId;
            createParams.Name = containerName;
            createParams.HostConfig = new HostConfig() { ExtraHosts = ["host.docker.internal:host-gateway"] };

            // TODO (#164): this hangs when the container fails to start. Fix this
            return await this._client.Containers.CreateContainerAsync(createParams);
        }
        catch (DockerApiException ex)
        {
            _logger.LogError(ex, "[Docker API Error] Status: {StatusCode} | Message: {Message}", ex.StatusCode, ex.Message);
            return new Result<CreateContainerResponse>(Error.New(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Unexpected Error] {Message}", ex.Message);
            return new Result<CreateContainerResponse>(Error.New(ex));
        }
    }

    public async Task<Result<Unit>> DeleteContainerAsync(string id, Option<ContainerRemoveParameters> parameters = default)
    {
        try
        {
            Result<ContainerListResponse> container = await this.GetContainerByIdAsync(id, false);
            return await container.Match(
                async c =>
                {
                    if (!string.Equals(c.State, "exited", StringComparison.OrdinalIgnoreCase))
                    {
                        string error = $"Cannot delete container {id} because it is not exited but rather {c.State}";
                        this._logger.LogError("Container not exited. Cannot delete. {Error}", error);
                        return new Result<Unit>(Error.FromObject(error));
                    }

                    await this._client.Containers.RemoveContainerAsync(c.ID, parameters.IfNone(new ContainerRemoveParameters()));
                    return new Result<Unit>(unit);
                },
                error => Task.FromResult(new Result<Unit>(error))
            );
        }
        catch (DockerApiException ex)
        {
            _logger.LogError(ex, "Failed to delete container {Id}", id);
            return new Result<Unit>(Error.New(ex));
        }
    }

    public async Task<Result<ContainerListResponse>> GetContainerByIdAsync(string id, bool isRunning = true)
    {
        IDictionary<string, IDictionary<string, bool>> idFilter = new Dictionary<string, IDictionary<string, bool>>()
        {
            ["id"] = new Dictionary<string, bool>() { { id, true } },
        };
        IList<ContainerListResponse> result = await this._client.Containers.ListContainersAsync(
            new ContainersListParameters() { Filters = idFilter, All = !isRunning }
        );
        return result
            .Find(_ => _.ID == id)
            .Match(
                Some: _ => new Result<ContainerListResponse>(_),
                None: () =>
                {
                    var isRunningText = isRunning ? "" : "not ";
                    return new Result<ContainerListResponse>(Error.FromObject($"No container found for {id} that is {isRunningText}running"));
                }
            );
    }

    public async Task<Result<ContainerStatus>> GetContainerStatusAsync(string id)
    {
        try
        {
            ContainerInspectResponse container = await this._client.Containers.InspectContainerAsync(id);
            string dockerState = container.State.Status.ToLowerInvariant();
            ContainerRunStatus? status = dockerState switch
            {
                "created" => ContainerRunStatus.Created,
                "restarting" => ContainerRunStatus.Restarting,
                "running" => ContainerRunStatus.Running,
                "removing" => ContainerRunStatus.Removing,
                "paused" => ContainerRunStatus.Paused,
                "exited" => container.State.ExitCode == 0 ? ContainerRunStatus.Succeeded : ContainerRunStatus.Failed,
                "dead" => ContainerRunStatus.Dead,
                _ => null,
            };
            if (status is null)
            {
                return this.UnsupportedContainerState(id, dockerState);
            }

            long? exitCode = status is ContainerRunStatus.Succeeded or ContainerRunStatus.Failed or ContainerRunStatus.Dead
                ? container.State.ExitCode
                : null;
            string? healthStatus = container.State.Health?.Status;
            DateTimeOffset? finishedAt = DateTimeOffset.TryParse(
                container.State.FinishedAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset parsedFinishedAt
            )
                ? parsedFinishedAt
                : null;
            return new Result<ContainerStatus>(new ContainerStatus(status.Value, exitCode, healthStatus, finishedAt));
        }
        catch (DockerApiException ex)
        {
            this._logger.LogError(ex, "Failed to get status for container {Id}", id);
            return new Result<ContainerStatus>(Error.New(ex));
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "[Unexpected Error] {Message}", ex.Message);
            return new Result<ContainerStatus>(Error.New(ex));
        }
    }

    public async Task<Result<MultiplexedStream>> GetContainerLogsAsync(string id)
    {
        try
        {
            MultiplexedStream logs = await this._client.Containers.GetContainerLogsAsync(
                id,
                tty: false,
                new ContainerLogsParameters { ShowStdout = true, ShowStderr = true }
            );
            return new Result<MultiplexedStream>(logs);
        }
        catch (DockerApiException ex)
        {
            this._logger.LogError(ex, "Failed to get logs for container {Id}", id);
            return new Result<MultiplexedStream>(Error.New(ex));
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "[Unexpected Error] {Message}", ex.Message);
            return new Result<MultiplexedStream>(Error.New(ex));
        }
    }

    private Result<ContainerStatus> UnsupportedContainerState(string id, string state)
    {
        string error = $"Container {id} has an unsupported state: {state}";
        this._logger.LogError("{Error}", error);
        return new Result<ContainerStatus>(Error.FromObject(error));
    }

    public async Task<Result<Unit>> StartContainerAsync(string id, Option<ContainerStartParameters> parameters = default)
    {
        try
        {
            Result<ContainerListResponse> container = await this.GetContainerByIdAsync(id, false);
            return await container.Match(
                async c =>
                {
                    await this._client.Containers.StartContainerAsync(c.ID, parameters.IfNone(new ContainerStartParameters()));
                    return new Result<Unit>(unit);
                },
                error => Task.FromResult(new Result<Unit>(error))
            );
        }
        catch (DockerApiException ex)
        {
            _logger.LogError(ex, "Failed to start container {Id}", id);
            return new Result<Unit>(Error.New(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Unexpected Error] {Message}", ex.Message);
            return new Result<Unit>(Error.New(ex));
        }
    }

    public async Task<Result<Unit>> StopContainerAsync(string id)
    {
        try
        {
            Result<ContainerListResponse> container = await this.GetContainerByIdAsync(id);
            return await container.Match(
                async c =>
                {
                    await this._client.Containers.StopContainerAsync(c.ID, new ContainerStopParameters());
                    return new Result<Unit>(unit);
                },
                error => Task.FromResult(new Result<Unit>(error))
            );
        }
        catch (DockerApiException ex)
        {
            _logger.LogError(ex, "Failed to stop container {Id}", id);
            return new Result<Unit>(Error.New(ex));
        }
    }
}
