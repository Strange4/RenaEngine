// AI contribution: No substantial AI-generated code
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Rena.Server.Rendering;

public interface IReplayManager
{
    Task<string> SaveReplayAsync(List<RenderableChange> frames, CancellationToken ct);
    Task<List<RenderableChange>?> GetReplayAsync(string replayId, CancellationToken ct);
}

public class ReplayManager : IReplayManager
{
    private readonly string _replayPath;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ReplayManager(IOptions<RenaOptions> renaOptions)
    {
        _replayPath = renaOptions.Value.ReplayPath;
        Directory.CreateDirectory(_replayPath);
    }

    public async Task<List<RenderableChange>?> GetReplayAsync(string replayId, CancellationToken ct)
    {
        // Path Combine adapts to different os path separators
        string path = Path.Combine(_replayPath, replayId + ".json");
        if (!File.Exists(path))
            return null;
        using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await JsonSerializer.DeserializeAsync<List<RenderableChange>>(fs, JsonOptions, ct);
    }

    public async Task<string> SaveReplayAsync(List<RenderableChange> changes, CancellationToken ct)
    {
        // A replay file is generated for each completed game.
        string replayId = Guid.NewGuid() + ".json";
        string replayPath = Path.Combine(_replayPath, replayId);
        using (FileStream fs = new(replayPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(fs, changes, JsonOptions, ct);
        }
        return replayId;
    }

    //TODO: Return match history with list of replays of a particular player for spectator to view
}
