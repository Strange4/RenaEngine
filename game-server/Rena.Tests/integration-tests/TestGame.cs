// AI contribution: No substantial AI-generated code
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Rena.GameEngine;
using Rena.Server.Events;

namespace Rena.Tests.Integration;

[DataContract]
public class GameState
{
    [DataMember(Order = 1)]
    public int X;
}

[DataContract]
public class GameAction
{
    [DataMember(Order = 1)]
    public int Y;
}

public class TestGame : IGame<GameState, GameAction>
{
    public readonly GameState State = new() { X = 0 };
    public bool IsOver = false;
    public ILogger? Logger { get; set; }
    public readonly Dictionary<string, PlayerStatistics> PlayerStatistics = [];

    public string GetName() => "Example game";

    public Dictionary<string, GameState> GetInitial(HashSet<string> players)
    {
        return players.ToDictionary(player => player, _ => State);
    }

    public Dictionary<string, GameState> DoAction(Dictionary<string, GameAction> actions)
    {
        string[] availablePlayerColors = ["red", "blue", "green", "orange", "tan", "rebeccapurple"];
        Dictionary<string, GameState> playerStates = [];

        int index = 0;
        foreach (var (player, action) in actions)
        {
            // if they input the number 7 the game is over and they "win"
            if (action.Y == 7)
            {
                IsOver = true;
                GameState winState = new() { X = 1 };
                playerStates.Add(player, winState);
            }
            else
            {
                playerStates.Add(player, State);
            }

            // Set the player statistics
            if (!this.PlayerStatistics.TryGetValue(player, out PlayerStatistics? stats))
            {
                stats = new() { Score = 0, Color = availablePlayerColors[index % availablePlayerColors.Length] };
                this.PlayerStatistics[player] = stats;
            }

            stats.Score++;

            index++;
        }
        return playerStates;
    }

    public Dictionary<string, PlayerStatistics> GetAllPlayerStatistics()
    {
        return this.PlayerStatistics;
    }

    public bool IsGameOver() => IsOver;

    public List<GameRenderable> GetAllRenderables() => [];
}
