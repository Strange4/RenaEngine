// AI contribution: Below 50% AI-generated
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading.Channels;
using LanguageExt;
using Microsoft.Extensions.Logging;
using ProtoBuf;
using Rena.GameEngine;
using Rena.Server.Events;
using Rena.Utility;

namespace Rena.Server.GameSockets;

using Connection = Tuple<WebSocket, ChannelWriter<Result<bool>>>;

internal class GameRoom<G, S, A>
    where G : IGame<S, A>, new()
    where S : class
    where A : class
{
    private const int MAX_MESSAGE_SIZE_BYTES = 8000;
    private readonly ConcurrentDictionary<string, Connection> _connections;

    private readonly int _roomSize;
    private readonly int _turnTimeoutMilliseconds;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    public readonly IGameRoomObserver? GameRoomObserver;
    public readonly IReplayManager ReplayManager;
    public string? ReplayId { get; set; }

    public bool IsStarted { get; private set; } = false;

    public bool IsFull => _connections.Count >= _roomSize;

    public bool IsEmpty => _connections.IsEmpty;

    public GameRoom(
        int roomSize,
        ILogger logger,
        IReplayManager replayManager,
        IGameRoomObserver? renderableWatcher = null,
        int turnTimeoutMilliseconds = 400,
        TimeProvider? timeProvider = null
    )
    {
        _connections = [];
        GameRoomObserver = renderableWatcher;
        _roomSize = roomSize;
        _turnTimeoutMilliseconds = turnTimeoutMilliseconds;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
        this.ReplayManager = replayManager;
    }

    public bool AddPlayer(string playerId, Connection connectionInfo)
    {
        return _connections.TryAdd(playerId, connectionInfo);
    }

    public Result<bool> RemovePlayer(string playerId)
    {
        return new(_connections.TryRemove(playerId, out _));
    }

    public async Task RunRoom(CancellationToken cancelToken = default)
    {
        if (this.IsEmpty)
        {
            this._logger.LogDebug("Room empty, didn't start game");
            return;
        }

        this._logger.LogDebug("Starting the room");
        this.IsStarted = true;

        IGame<S, A> game = new G { Logger = this._logger };
        Dictionary<string, S> statesToSend = game.GetInitial([.. _connections.Keys]);

        // Set all start renderables
        this.GameRoomObserver?.SetGameState(game.GetAllRenderables(), game.GetAllPlayerStatistics());

        while (!game.IsGameOver() && !this.IsEmpty)
        {
            this._logger.LogDebug("playing a turn in the room");
            Dictionary<string, A> actions = await this.SendAndWaitForResult(statesToSend, cancelToken);

            if (this.IsEmpty)
            {
                break;
            }

            statesToSend = game.DoAction(actions);

            // After an action, the renderables may have changed. Set them again
            this.GameRoomObserver?.SetGameState(game.GetAllRenderables(), game.GetAllPlayerStatistics());
        }

        this._logger.LogDebug("ended the game");

        if (GameRoomObserver is GameRoomBroadcaster broadcaster)
        {
            try
            {
                // ReplayId is null if the game was not a test game which shouldn't be possible since only registerForTest exists.
                string replayId = await this.ReplayManager.SaveReplayAsync(this.ReplayId + ".json", broadcaster.GetHistory(), cancelToken);
                this._logger.LogDebug("Saved replay {ReplayId} ", replayId);
            }
            catch (Exception ex)
            {
                this._logger.LogDebug(ex, "Failed to save replay");
            }
        }

        // Send to all the listeners that the game ended sucessfully
        foreach (var id in _connections.Keys.ToList())
        {
            ChannelWriter<Result<bool>> waitingListener = _connections[id].Item2;
            await waitingListener.WriteAsync(new(true), cancelToken);
        }
    }

    public ICollection<string> PlayerIds => _connections.Keys;

    private bool RemoveDisconnectedPlayer(string playerId, WebSocket connection)
    {
        if (connection.State == WebSocketState.Open)
        {
            return false;
        }

        this._logger.LogWarning("Player {Id} has disconnected (WebSocket state: {State})", playerId, connection.State);
        this.RemovePlayer(playerId);
        return true;
    }

    private async Task<Dictionary<string, A>> SendAndWaitForResult(Dictionary<string, S> playerToState, CancellationToken cancelToken = default)
    {
        Dictionary<string, S> pendingStates = playerToState.Where(player => _connections.ContainsKey(player.Key)).ToDictionary();

        if (pendingStates.Count == 0)
        {
            return [];
        }

        foreach ((string id, S state) in pendingStates)
        {
            await this.SendStateToPlayer(id, state, cancelToken);

            if (this.IsEmpty)
            {
                return [];
            }
        }

        Dictionary<string, A> results = [];

        foreach ((string id, var _) in pendingStates)
        {
            await this.ReceiveActionFromPlayer(id, results, cancelToken);
        }

        return results;
    }

    private async Task SendStateToPlayer(string id, S state, CancellationToken cancelToken = default)
    {
        if (!_connections.TryGetValue(id, out Connection? connectionInfo))
        {
            return;
        }

        this._logger.LogDebug("sending state to player {Id}", id);
        (WebSocket connection, ChannelWriter<Result<bool>> _) = connectionInfo;
        if (this.RemoveDisconnectedPlayer(id, connection))
        {
            return;
        }

        using MemoryStream stream = new();
        Serializer.Serialize(stream, state);
        using CancellationTokenSource timeout = new(TimeSpan.FromMilliseconds(_turnTimeoutMilliseconds), _timeProvider);
        using CancellationTokenSource linkedTimeout = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancelToken);
        try
        {
            await SplitAndSend(stream, connection, WebSocketMessageType.Binary, linkedTimeout.Token);
        }
        catch (OperationCanceledException exception)
        {
            this.HandleWebsocketCancellation(exception, timeout, true);
        }
    }

    private async Task ReceiveActionFromPlayer(string id, Dictionary<string, A> results, CancellationToken cancelToken = default)
    {
        if (!_connections.TryGetValue(id, out Connection? connectionInfo))
        {
            return;
        }

        (WebSocket connection, ChannelWriter<Result<bool>> _) = connectionInfo;
        if (this.RemoveDisconnectedPlayer(id, connection))
        {
            return;
        }

        bool done = false;
        byte[] buffer = new byte[1024];
        using MemoryStream stream = new();
        this._logger.LogDebug("receiving state from player {Id}", id);
        while (!done)
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromMilliseconds(_turnTimeoutMilliseconds), _timeProvider);
            using CancellationTokenSource linkedTimeout = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancelToken);
            try
            {
                WebSocketReceiveResult result = await connection.ReceiveAsync(buffer, linkedTimeout.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    this._logger.LogWarning("Player {Id} closed the WebSocket connection", id);
                    this.RemovePlayer(id);
                    break;
                }

                await stream.WriteAsync(buffer.AsMemory(0, result.Count), linkedTimeout.Token);
                // TODO: #164 We should update the player status based on the docker container and remove them from the game.
                // If a real player gets disconnected from a testing game, testing game should abort (since it will be bots playing againts bots).
                done = result.EndOfMessage;
            }
            catch (OperationCanceledException exception)
            {
                this.HandleWebsocketCancellation(exception, timeout, false);
            }
        }

        if (!_connections.ContainsKey(id))
        {
            return;
        }

        // reset the position so that the deserializer can read it
        stream.Position = 0;

        A action = Serializer.Deserialize<A>(stream);
        results.Add(id, action);
    }

    private static async Task SplitAndSend(
        MemoryStream stream,
        WebSocket websocket,
        WebSocketMessageType type,
        CancellationToken token,
        int messageSize = MAX_MESSAGE_SIZE_BYTES
    )
    {
        //always returns true since MemoryStream was created by default constructor
        _ = stream.TryGetBuffer(out ArraySegment<byte> segment);

        // Need to always send at least 1 message even if there is no data to actually send since
        // protobuf can simplify an int = 0 into 0 bytes
        int numMessages = Math.Max(1, (int)Math.Ceiling(segment.Count / (double)messageSize));

        for (int i = 0; i < numMessages; i++)
        {
            bool isLastMessage = i == numMessages - 1;

            int currentIndex = messageSize * i;
            await websocket.SendAsync(segment.Slice(currentIndex, Math.Min(segment.Count - currentIndex, messageSize)), type, isLastMessage, token);
        }
    }

    /// <summary>
    /// Handles the cancellation token being cancelled inside a room.
    /// </summary>
    /// <param name="e">The original cancellation exception to be thrown as a fallback</param>
    /// <param name="timeoutSource">The source to be queried and handled if true</param>
    /// <param name="isSend">Flag to change handling depending on sending/receiving</param>
    private void HandleWebsocketCancellation(OperationCanceledException e, CancellationTokenSource timeoutSource, bool isSend)
    {
        if (!timeoutSource.IsCancellationRequested)
        {
            _logger.LogInformation("Game Room has been cancelled. Shutting it down.");
            throw e;
        }
        throw new TimeoutException(isSend ? "Timed out while sending game state." : "Timed out waiting for player action.", e);
    }
}
