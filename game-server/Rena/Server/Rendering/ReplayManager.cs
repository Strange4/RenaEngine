// AI contribution: No substantial AI-generated code
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Rena.Server.Rendering;

public interface IReplayManager
{
    Task<string> SaveReplayAsync(string replayId, List<RenderableChange> frames, CancellationToken ct);
    string? GetReplayPath(string replayId);
}

public class ReplayManager : IReplayManager
{
    private readonly string _replayPath;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ReplayManager(IOptions<RenaOptions> renaOptions)
    {
        _replayPath = Path.GetFullPath(renaOptions.Value.ReplaysDirectory);
    }

    public string? GetReplayPath(string replayId)
    {
        // Path Combine adapts to different os path separators
        string path = Path.Combine(_replayPath, replayId + ".json");
        if (!File.Exists(path))
            return null;
        return path;
    }

    public async Task<string> SaveReplayAsync(string replayId, List<RenderableChange> changes, CancellationToken ct)
    {
        if (!Directory.Exists(_replayPath))
            Directory.CreateDirectory(_replayPath);

        // A replay file is generated for each completed game.
        string replayPath = Path.Combine(_replayPath, replayId);
        using (FileStream fs = new(replayPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(fs, changes, JsonOptions, ct);
        }
        return replayId;
    }

    //TODO: Return match history with list of replays of a particular player for spectator to view
    //TODO: Implement strategy to limit the number of replays stored since not every replay is worth keeping. Maybe keep last X replays for each player.
}
