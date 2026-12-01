// AI contribution: No substantial AI-generated code
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading.Channels;

using LanguageExt;

using Microsoft.Extensions.Logging;

using ProtoBuf;

using Rena.GameEngine;
using Rena.Server.Rendering;
using Rena.Utility;

namespace Rena.Server.GameSockets;

using Connection = Tuple<WebSocket, ChannelWriter<Result<bool>>>;

internal class GameRoom<G, S, A>
    where G : IGame<S, A>, new()
    where S : class
    where A : class
{
    private readonly ConcurrentDictionary<string, Connection> _connections;

    private readonly int _roomSize;
    private readonly int _turnTimeoutMilliseconds;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    public readonly IRenderableWatcher? RenderableWatcher;

    public bool IsStarted { get; private set; } = false;

    public bool IsFull => _connections.Count >= _roomSize;

    public bool IsEmpty => _connections.IsEmpty;

    public GameRoom(
        int roomSize,
        ILogger logger,
        IRenderableWatcher? renderableWatcher = null,
        int turnTimeoutMilliseconds = 400,
        TimeProvider? timeProvider = null
    )
    {
        _connections = [];
        RenderableWatcher = renderableWatcher;
        _roomSize = roomSize;
        _turnTimeoutMilliseconds = turnTimeoutMilliseconds;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    public bool AddPlayer(string playerId, Connection connectionInfo)
    {
        return _connections.TryAdd(playerId, connectionInfo);
    }

    public Result<bool> RemovePlayer(string playerId)
    {
        return this.RemovePlayer(playerId, null);
    }

    private Result<bool> RemovePlayer(string playerId, Exception? removalReason)
    {
        if (!_connections.TryRemove(playerId, out Connection? connection))
        {
            return new(false);
        }

        // TODO Review this, shouldn't have conditional logging
        if (removalReason is not null && !connection.Item2.TryWrite(new(removalReason)))
        {
            this._logger.LogWarning("Could not notify removed player {Id} about the connection failure", playerId);
        }

        return new(true);
    }

    public async Task RunRoom()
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
        this.RenderableWatcher?.SetCurrentRenderables(game.GetAllRenderables());

        while (!game.IsGameOver() && !this.IsEmpty)
        {
            this._logger.LogDebug("playing a turn in the room");
            Dictionary<string, A> actions = await this.SendAndWaitForResult(statesToSend);

            if (this.IsEmpty)
            {
                break;
            }

            statesToSend = game.DoAction(actions);

            // After an action, the renderables may have changed. Set them again
            this.RenderableWatcher?.SetCurrentRenderables(game.GetAllRenderables());
        }

        this._logger.LogDebug("ended the game");

        // Send to all the listeners that the game ended sucessfully
        foreach (var id in _connections.Keys.ToList())
        {
            ChannelWriter<Result<bool>> waitingListener = _connections[id].Item2;
            await waitingListener.WriteAsync(new(true));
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

    private async Task<Dictionary<string, A>> SendAndWaitForResult(Dictionary<string, S> playerToState)
    {
        Dictionary<string, S> pendingStates = playerToState.Where(player => _connections.ContainsKey(player.Key)).ToDictionary();

        if (pendingStates.Count == 0)
        {
            return [];
        }

        foreach ((string id, S state) in pendingStates)
        {
            if (!_connections.TryGetValue(id, out Connection? connectionInfo))
            {
                continue;
            }

            this._logger.LogDebug("sending state to player {Id}", id);
            (WebSocket connection, ChannelWriter<Result<bool>> _) = connectionInfo;
            if (this.RemoveDisconnectedPlayer(id, connection))
            {
                continue;
            }

            using MemoryStream stream = new();
            Serializer.Serialize(stream, state);
            // TODO (#164): break down the message in to smaller ones instead of sending it all at once
            try
            {
                using CancellationTokenSource timeout = new(TimeSpan.FromMilliseconds(_turnTimeoutMilliseconds), _timeProvider);
                await connection.SendAsync(new ArraySegment<byte>(stream.ToArray()), WebSocketMessageType.Binary, true, timeout.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException || exception is WebSocketException)
            {
                this._logger.LogWarning(exception, "Player {Id} timed out or crashed while receiving game state", id);
                Exception removalReason = exception is OperationCanceledException
                    ? new TimeoutException("Timed out while receiving game state.", exception)
                    : exception;
                this.RemovePlayer(id, removalReason);
            }

            if (this.IsEmpty)
            {
                return [];
            }
        }

        Dictionary<string, A> results = [];

        foreach ((string id, var _) in pendingStates)
        {
            if (!_connections.TryGetValue(id, out Connection? connectionInfo))
            {
                continue;
            }

            (WebSocket connection, ChannelWriter<Result<bool>> _) = connectionInfo;
            if (this.RemoveDisconnectedPlayer(id, connection))
            {
                continue;
            }

            bool done = false;
            byte[] buffer = new byte[1024];
            using MemoryStream stream = new();
            this._logger.LogDebug("receiving state from player {Id}", id);
            try
            {
                while (!done)
                {
                    using CancellationTokenSource timeout = new(TimeSpan.FromMilliseconds(_turnTimeoutMilliseconds), _timeProvider);
                    WebSocketReceiveResult result = await connection.ReceiveAsync(buffer, timeout.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        this._logger.LogWarning("Player {Id} closed the WebSocket connection", id);
                        this.RemovePlayer(id);
                        break;
                    }

                    await stream.WriteAsync(buffer.AsMemory(0, result.Count));
                    // TODO: #164 We should update the player status based on the docker container and remove them from the game.
                    // If a real player gets disconnected from a testing game, testing game should abort (since it will be bots playing againts bots).
                    done = result.EndOfMessage;
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException || exception is WebSocketException)
            {
                this._logger.LogWarning(exception, "Player {Id} timed out or crashed while sending an action", id);
                Exception removalReason = exception is OperationCanceledException
                    ? new TimeoutException("Timed out waiting for player action.", exception)
                    : exception;
                this.RemovePlayer(id, removalReason);
                continue;
            }

            if (!_connections.ContainsKey(id))
            {
                continue;
            }

            // reset the position so that the deserializer can read it
            stream.Position = 0;

            A action = Serializer.Deserialize<A>(stream);
            results.Add(id, action);
        }

        return results;
    }
}
