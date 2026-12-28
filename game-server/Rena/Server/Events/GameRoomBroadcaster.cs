// AI contribution: No substantial AI-generated code
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Rena.Server.Events;

/// <summary> Observes a game room for game state changes and publishes them to anyone who might want to watch as a single json serialized output.</summary>
internal class GameRoomBroadcaster : IGameRoomObserver
{
    private readonly ConcurrentDictionary<Channel<UpdateMessage>, byte> _subscribers = new();
    private readonly List<UpdateMessage> _eventHistory = [];
    private List<GameRenderable> _lastRenderables = [];
    private Dictionary<string, PlayerStatistics> _lastPlayerStatistics = [];
    private readonly Lock _lock = new();
    private int _nextUpdateIndex = 0;

    public void SetGameState(List<GameRenderable> renderables, Dictionary<string, PlayerStatistics> stats)
    {
        lock (_lock)
        {
            RenderableChangeEvent? renderableChangeEvent = this.CreateRenderableChangeEvent(renderables);
            PlayerStatsChangeEvent? playerStatsChangeEvent = this.CreatePlayerStatsChangeEvent(stats);

            List<object> eventsToSend = new(2);

            if (renderableChangeEvent != null)
                eventsToSend.Add(renderableChangeEvent);
            if (playerStatsChangeEvent != null)
                eventsToSend.Add(playerStatsChangeEvent);

            UpdateMessage updateMessage = new() { Index = _nextUpdateIndex, Events = eventsToSend };
            _nextUpdateIndex++;

            foreach (Channel<UpdateMessage> subscriber in _subscribers.Keys)
            {
                subscriber.Writer.TryWrite(updateMessage);
            }
            _lastRenderables = renderables;
            _lastPlayerStatistics = stats;
            _eventHistory.Add(updateMessage);
        }
    }

    public List<UpdateMessage> GetHistory()
    {
        lock (_lock)
        {
            return [.. _eventHistory];
        }
    }

    public Channel<UpdateMessage> Connect()
    {
        Channel<UpdateMessage> channel = Channel.CreateUnbounded<UpdateMessage>();
        lock (_lock)
        {
            foreach (UpdateMessage message in _eventHistory)
            {
                channel.Writer.TryWrite(message);
            }

            _subscribers.TryAdd(channel, 0);
        }

        return channel;
    }

    public void Disconnect(Channel<UpdateMessage> channel)
    {
        _subscribers.TryRemove(channel, out _);
        channel.Writer.TryComplete();
    }

    private RenderableChangeEvent? CreateRenderableChangeEvent(List<GameRenderable> newRenderables)
    {
        List<GameRenderableDiff> diff = RenderableDiffer.GetRenderableDiff(_lastRenderables, newRenderables);
        if (diff.Count == 0)
            return null;

        return new() { Changes = diff };
    }

    private PlayerStatsChangeEvent? CreatePlayerStatsChangeEvent(Dictionary<string, PlayerStatistics> newPlayerStats)
    {
        Dictionary<string, PlayerStatsDiff> playerToDiff = new(Math.Max(this._lastPlayerStatistics.Count, newPlayerStats.Count));

        foreach (KeyValuePair<string, PlayerStatistics> kvp in newPlayerStats)
        {
            _lastPlayerStatistics.TryGetValue(kvp.Key, out PlayerStatistics? oldStat);

            PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(oldStat, kvp.Value);
            if (diff != null)
                playerToDiff.Add(kvp.Key, diff.Value);
        }

        foreach (KeyValuePair<string, PlayerStatistics> kvp in this._lastPlayerStatistics)
        {
            if (!newPlayerStats.ContainsKey(kvp.Key))
            {
                PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(kvp.Value, null);
                if (diff != null)
                    playerToDiff.Add(kvp.Key, diff.Value);
            }
        }

        if (playerToDiff.Count == 0)
            return null;

        return new() { PlayerStatistics = playerToDiff };
    }
}

internal readonly struct UpdateMessage
{
    public int Index { get; init; }
    public List<object> Events { get; init; }
}
