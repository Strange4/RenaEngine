// AI contribution: No substantial AI-generated code
using Docker.DotNet;
using Docker.DotNet.Models;
using LanguageExt;
using LanguageExt.Common;
using Microsoft.Extensions.Logging;
using static LanguageExt.Prelude;

namespace Rena.Server.DockerManager;

public interface IDockerContainerService
{
    Task<Result<ContainerListResponse>> GetContainerByIdAsync(string id, bool isRunning = true);
    Task<Result<ContainerListResponse>> GetContainerByNameAsync(string name, bool isRunning = true);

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
            if (!container.IsSuccess)
            {
                container = await this.GetContainerByNameAsync(id, false);
            }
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

    public async Task<Result<ContainerListResponse>> GetContainerByNameAsync(string name, bool isRunning = true)
    {
        IDictionary<string, IDictionary<string, bool>> nameFilter = new Dictionary<string, IDictionary<string, bool>>()
        {
            ["name"] = new Dictionary<string, bool>() { { name, true } },
        };
        IList<ContainerListResponse> result = await this._client.Containers.ListContainersAsync(
            new ContainersListParameters() { Filters = nameFilter, All = !isRunning }
        );
        return result
            .Find(_ => _.Names.Any(n => n.TrimStart('/') == name))
            .Match(
                Some: _ => new Result<ContainerListResponse>(_),
                None: () =>
                {
                    var isRunningText = isRunning ? "" : "not ";
                    return new Result<ContainerListResponse>(Error.FromObject($"No container found for {name} that is {isRunningText}running"));
                }
            );
    }

    public async Task<Result<Unit>> StartContainerAsync(string id, Option<ContainerStartParameters> parameters = default)
    {
        try
        {
            Result<ContainerListResponse> container = await this.GetContainerByIdAsync(id, false);
            if (!container.IsSuccess)
            {
                container = await this.GetContainerByNameAsync(id, false);
            }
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
            if (!container.IsSuccess)
            {
                container = await this.GetContainerByNameAsync(id);
            }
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
