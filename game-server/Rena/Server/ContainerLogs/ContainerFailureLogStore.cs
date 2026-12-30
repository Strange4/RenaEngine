using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rena.Server.ContainerLogs;

/// <summary>A saved log snapshot for one failed bot container.</summary>
public sealed record ContainerFailureLog(
    string ContainerId,
    string RunId,
    int ParticipantId,
    DateTimeOffset FailedAt,
    string FailureReason,
    string Stdout,
    string Stderr,
    bool LogsTruncated
);

/// <summary>A page of failed-container logs belonging to one participant.</summary>
public sealed record ContainerFailureLogPage(IReadOnlyList<ContainerFailureLog> Logs, int Page, int PageSize, int TotalCount, int TotalPages);

internal interface IContainerFailureLogStore
{
    Task SaveAsync(ContainerFailureLog log, CancellationToken cancellationToken = default);

    Task<bool> ContainsAsync(int participantId, string containerId, CancellationToken cancellationToken = default);

    Task<ContainerFailureLogPage> GetPageAsync(int participantId, int page, int pageSize, CancellationToken cancellationToken = default);
}

internal sealed class JsonContainerFailureLogStore : IContainerFailureLogStore
{
    private readonly string _directory;

    public JsonContainerFailureLogStore(string directory)
    {
        this._directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(this._directory);
    }

    public async Task SaveAsync(ContainerFailureLog log, CancellationToken cancellationToken = default)
    {
        string participantDirectory = this.GetParticipantDirectory(log.ParticipantId);
        Directory.CreateDirectory(participantDirectory);
        string fileName = GetFileName(log.ContainerId);
        string destination = Path.Combine(participantDirectory, fileName);
        string temporaryFile = Path.Combine(participantDirectory, $"{Guid.NewGuid():N}.tmp");

        try
        {
            await using (FileStream stream = new(temporaryFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, log, cancellationToken: cancellationToken);
            }

            File.Move(temporaryFile, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
            {
                File.Delete(temporaryFile);
            }
        }
    }

    public async Task<ContainerFailureLogPage> GetPageAsync(int participantId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        string participantDirectory = this.GetParticipantDirectory(participantId);
        if (!Directory.Exists(participantDirectory))
        {
            return new ContainerFailureLogPage([], page, pageSize, 0, 0);
        }

        List<ContainerFailureLog> logs = [];
        foreach (string filePath in Directory.EnumerateFiles(participantDirectory, "*.json"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            ContainerFailureLog log = await JsonSerializer.DeserializeAsync<ContainerFailureLog>(stream, cancellationToken: cancellationToken)
                ?? throw new InvalidDataException($"Container log file {Path.GetFileName(filePath)} is empty.");
            if (log.ParticipantId == participantId)
            {
                logs.Add(log);
            }
        }

        logs.Sort(
            (left, right) =>
            {
                int byTime = right.FailedAt.CompareTo(left.FailedAt);
                return byTime != 0 ? byTime : StringComparer.Ordinal.Compare(right.ContainerId, left.ContainerId);
            }
        );

        long offset = ((long)page - 1) * pageSize;
        int totalCount = logs.Count;
        IReadOnlyList<ContainerFailureLog> pageLogs = offset >= totalCount ? [] : logs.Skip((int)offset).Take(pageSize).ToArray();
        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new ContainerFailureLogPage(pageLogs, page, pageSize, totalCount, totalPages);
    }

    public Task<bool> ContainsAsync(int participantId, string containerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string filePath = Path.Combine(this.GetParticipantDirectory(participantId), GetFileName(containerId));
        return Task.FromResult(File.Exists(filePath));
    }

    private static string GetFileName(string containerId)
    {
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(containerId))).ToLowerInvariant();
        return $"{hash}.json";
    }

    private string GetParticipantDirectory(int participantId) => Path.Combine(this._directory, participantId.ToString(CultureInfo.InvariantCulture));
}
