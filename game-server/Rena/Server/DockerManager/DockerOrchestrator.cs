// AI contribution: No substantial AI-generated code
using Docker.DotNet;
using Docker.DotNet.Models;
using LanguageExt;
using LanguageExt.Common;
using Microsoft.Extensions.Logging;
using Rena.Generator;

namespace Rena.Server.DockerManager;

public interface IDockerService
{
    public Task<Result<string>> CreateOrReplaceImageAsync(
        string playerId,
        string zipFilePath,
        string dockerFilePath,
        string language,
        Option<IDictionary<string, string>> buildArgs = default
    );
    public Task<Result<Unit>> StartContainerWithIdAsync(string containerId);
    public Task<Result<ContainerStatus>> GetContainerStatusAsync(string containerId);
    public Task<Result<MultiplexedStream>> GetContainerLogsAsync(string containerId);
    public Task<Result<Unit>> CreateAndStartContainerWithIdAsync(
        string containerId,
        string imageId,
        Option<IDictionary<string, string>> envVars = default,
        Option<IDictionary<string, string>> labels = default
    );
    public Task<Result<Unit>> KillContainerWithIdAsync(string containerId);
    public Task<Result<Unit>> DeleteContainerWithIdAsync(string containerId);
}

public abstract class AbstractDockerService(IDockerClient dockerClient, ILogger logger)
{
    protected readonly IDockerClient _client = dockerClient;
    protected readonly ILogger _logger = logger;
}

public class DockerService : AbstractDockerService, IDockerService
{
    private readonly DockerContainerService _containers;
    private readonly DockerImageService _images;
    private readonly Dictionary<string, IDockerBuildContextStrategy> _buildContextStrategies;

    public DockerService(IDockerClient dockerClient, ILogger logger)
        : this(dockerClient, logger, ILanguageFactory.SupportedLanguageFactories.Select(f => f.CreateBuildContextStrategy())) { }

    public DockerService(IDockerClient dockerClient, ILogger logger, IEnumerable<IDockerBuildContextStrategy> buildContextStrategies)
        : base(dockerClient, logger)
    {
        this._containers = new DockerContainerService(dockerClient, logger);
        this._images = new DockerImageService(dockerClient, logger);
        this._buildContextStrategies = buildContextStrategies.ToDictionary(strategy => strategy.LanguageName, StringComparer.Ordinal);
    }

    public async Task<Result<Unit>> CreateAndStartContainerWithIdAsync(
        string containerId,
        string imageId,
        Option<IDictionary<string, string>> envVars = default,
        Option<IDictionary<string, string>> labels = default
    )
    {
        var createParameters = new CreateContainerParameters
        {
            Env = envVars.IfNone(new Dictionary<string, string>()).Select(pair => $"{pair.Key}={pair.Value}").ToList(),
            Labels = labels.IfNone(new Dictionary<string, string>()),
        };
        Result<CreateContainerResponse> created = await this._containers.CreateContainerAsync(imageId, containerId, createParameters);

        return await created.Match(
            async response =>
            {
                if (string.IsNullOrWhiteSpace(response.ID))
                {
                    var error = Error.FromObject($"Docker did not return an ID for container {containerId}");
                    this._logger.LogError("{Error}", error);
                    return new Result<Unit>(error);
                }

                return await this._containers.StartContainerAsync(response.ID);
            },
            error => Task.FromResult(new Result<Unit>(error))
        );
    }

    public async Task<Result<string>> CreateOrReplaceImageAsync(
        string playerId,
        string zipFilePath,
        string dockerFilePath,
        string language,
        Option<IDictionary<string, string>> buildArgs = default
    )
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            const string error = "A player ID is required to tag the Docker image.";
            this._logger.LogError(error);
            return new Result<string>(Error.FromObject(error));
        }

        if (!File.Exists(zipFilePath))
        {
            this._logger.LogError("Player archive {ZipFilePath} was not found", zipFilePath);
            return new Result<string>(Error.FromObject($"Player archive {zipFilePath} was not found"));
        }

        if (!File.Exists(dockerFilePath))
        {
            this._logger.LogError("Dockerfile {DockerFilePath} was not found", dockerFilePath);
            return new Result<string>(Error.FromObject($"Dockerfile {dockerFilePath} was not found"));
        }

        if (!this._buildContextStrategies.TryGetValue(language, out var buildContextStrategy))
        {
            string error = $"No Docker build context strategy is registered for supported language {language}.";
            this._logger.LogError(error);
            return new(Error.FromObject(error));
        }

        DockerImageBuildRequest request;
        try
        {
            request = new DockerImageBuildRequest
            {
                ImageName = playerId,
                Dockerfile = await File.ReadAllTextAsync(dockerFilePath),
                FilesArchivePath = zipFilePath,
                Language = language,
                BuildArgs = buildArgs.IfNone(new Dictionary<string, string>()),
            };
        }
        catch (OperationCanceledException ex)
        {
            this._logger.LogError(ex, "Couldn't read Dockerfile {Path}", dockerFilePath);
            return new(Error.New(ex));
        }

        Result<IDockerBuildContext> contextResult = await buildContextStrategy.CreateAsync(request);
        return await contextResult.Match(
            async context =>
            {
                await using (context)
                {
                    Result<Unit> imageResult = await this._images.CreateImageAsync(request, context.ContentPath);
                    return imageResult.Match(_ => new Result<string>(playerId), error => new Result<string>(error));
                }
            },
            error => Task.FromResult(new Result<string>(error))
        );
    }

    public Task<Result<Unit>> DeleteContainerWithIdAsync(string containerId)
    {
        return this._containers.DeleteContainerAsync(containerId);
    }

    public Task<Result<Unit>> KillContainerWithIdAsync(string containerId)
    {
        return this._containers.StopContainerAsync(containerId);
    }

    public Task<Result<Unit>> StartContainerWithIdAsync(string containerId)
    {
        return this._containers.StartContainerAsync(containerId);
    }

    public Task<Result<ContainerStatus>> GetContainerStatusAsync(string containerId)
    {
        return this._containers.GetContainerStatusAsync(containerId);
    }

    public Task<Result<MultiplexedStream>> GetContainerLogsAsync(string containerId)
    {
        return this._containers.GetContainerLogsAsync(containerId);
    }
}
