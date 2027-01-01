// AI contribution: No substantial AI-generated code
namespace Rena.Server.Events;

/// <summary>Watches the renderables being produced every update in a game</summary>
internal interface IGameRoomObserver
{
    /// <summary>Tells the game room observer the state of the game after an update after an update.</summary>
    public void SetGameState(List<GameRenderable> renderables, Dictionary<string, PlayerStatistics> stats);
}
