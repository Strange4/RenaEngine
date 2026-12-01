using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ProtoBuf;
using Rena.Server.GameSockets;
using Rena.Server.Rendering;

namespace Rena.Tests.Unit;

[TestFixture]
public class GameRoomTests
{
    [SetUp]
    public void SetUp()
    {
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(_ => []);
        MockGame.Mock.IsGameOver().Returns(false);
        MockGame.Mock.GetAllRenderables().Returns([]);
    }

    [Test]
    public async Task RunRoom_NoPlayersInRoom_StopsWithoutPlayingTurn()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger);

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.False);
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_PlayerRemovedBeforeStart_StopsWithoutPlayingTurn()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        room.RemovePlayer("player-1");
        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.False);
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
        await socket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await socket
            .DidNotReceive()
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunRoom_PlayerReceiveTimeout_RemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger, null, 20);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);
        CancellationToken sendToken = default;
        CancellationToken receiveToken = default;

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                sendToken = (CancellationToken)callInfo[3];
                return Task.CompletedTask;
            });
        socket
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                receiveToken = (CancellationToken)callInfo[1];
                await Task.Delay(Timeout.Infinite, receiveToken);
                return new WebSocketReceiveResult(0, WebSocketMessageType.Binary, true);
            });

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.True);
        Assert.That(sendToken.CanBeCanceled, Is.True);
        Assert.That(receiveToken.CanBeCanceled, Is.True);
        Assert.That(receiveToken, Is.Not.EqualTo(sendToken));
        Assert.That(sendToken.IsCancellationRequested, Is.False);
        Assert.That(receiveToken.IsCancellationRequested, Is.True);
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_ClosedWebSocket_RemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Closed);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.True);
        await socket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_OpenWebSocketCompletesTurnAndReturnsEndResult()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        using MemoryStream actionStream = new();
        Serializer.Serialize(actionStream, new GameAction { Y = 7 });
        byte[] actionBytes = actionStream.ToArray();

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        socket
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var buffer = (ArraySegment<byte>)callInfo[0];
                Array.Copy(actionBytes, 0, buffer.Array!, buffer.Offset, actionBytes.Length);
                return Task.FromResult(new WebSocketReceiveResult(actionBytes.Length, WebSocketMessageType.Binary, true));
            });

        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });
        MockGame.Mock.DoAction(Arg.Is<Dictionary<string, GameAction>>(actions => actions["player-1"].Y == 7)).Returns([]);
        MockGame.Mock.IsGameOver().Returns(false, true);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.False);
        Assert.That(await channel.Reader.ReadAsync(), Is.Not.Null);
        MockGame.Mock.Received(1).DoAction(Arg.Is<Dictionary<string, GameAction>>(actions => actions["player-1"].Y == 7));
    }

    [Test]
    public async Task RunRoom_CloseFrameRemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        socket
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true)));

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.True);
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_SendFailureRemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new WebSocketException("send failed"));

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        Assert.That(room.IsStarted, Is.True);
        await socket.DidNotReceive().ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>());
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_SendFailureForOnePlayer_ContinuesWithRemainingPlayer()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger);
        var failedSocket = Substitute.For<WebSocket>();
        var activeSocket = Substitute.For<WebSocket>();
        failedSocket.State.Returns(WebSocketState.Open);
        activeSocket.State.Returns(WebSocketState.Open);
        var failedChannel = Channel.CreateBounded<Utility.Result<bool>>(1);
        var activeChannel = Channel.CreateBounded<Utility.Result<bool>>(1);

        using MemoryStream actionStream = new();
        Serializer.Serialize(actionStream, new GameAction { Y = 7 });
        byte[] actionBytes = actionStream.ToArray();

        failedSocket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new WebSocketException("send failed"));
        activeSocket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        activeSocket
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var buffer = (ArraySegment<byte>)callInfo[0];
                Array.Copy(actionBytes, 0, buffer.Array!, buffer.Offset, actionBytes.Length);
                return Task.FromResult(new WebSocketReceiveResult(actionBytes.Length, WebSocketMessageType.Binary, true));
            });

        room.AddPlayer("player-failed", new(failedSocket, failedChannel.Writer));
        room.AddPlayer("player-active", new(activeSocket, activeChannel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState>
        {
            ["player-failed"] = new() { X = 0 },
            ["player-active"] = new() { X = 0 },
        });
        MockGame.Mock
            .DoAction(Arg.Is<Dictionary<string, GameAction>>(actions => actions.Count == 1 && actions["player-active"].Y == 7))
            .Returns([]);
        MockGame.Mock.IsGameOver().Returns(false, true);

        await room.RunRoom();

        Assert.That(room.PlayerIds, Is.EquivalentTo(["player-active"]));
        Assert.That(await activeChannel.Reader.ReadAsync(), Is.Not.Null);
        await failedSocket
            .DidNotReceive()
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>());
        MockGame.Mock.Received(1).DoAction(
            Arg.Is<Dictionary<string, GameAction>>(actions => actions.Count == 1 && actions["player-active"].Y == 7)
        );
    }

    [Test]
    public async Task RunRoom_NoPendingStatesSkipsActionReceive()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns([]);
        MockGame.Mock.DoAction(Arg.Any<Dictionary<string, GameAction>>()).Returns([]);
        MockGame.Mock.IsGameOver().Returns(false, true);

        await room.RunRoom();

        await socket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await socket
            .DidNotReceive()
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunRoom_PlayerRemovedDuringSend_SkipsItsStateSend()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger);
        var firstSocket = Substitute.For<WebSocket>();
        var secondSocket = Substitute.For<WebSocket>();
        firstSocket.State.Returns(WebSocketState.Open);
        secondSocket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(2);

        using MemoryStream actionStream = new();
        Serializer.Serialize(actionStream, new GameAction { Y = 7 });
        byte[] actionBytes = actionStream.ToArray();

        firstSocket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                room.RemovePlayer("player-2");
                return Task.CompletedTask;
            });
        firstSocket
            .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var buffer = (ArraySegment<byte>)callInfo[0];
                Array.Copy(actionBytes, 0, buffer.Array!, buffer.Offset, actionBytes.Length);
                return Task.FromResult(new WebSocketReceiveResult(actionBytes.Length, WebSocketMessageType.Binary, true));
            });

        room.AddPlayer("player-1", new(firstSocket, channel.Writer));
        room.AddPlayer("player-2", new(secondSocket, channel.Writer));
        MockGame
            .Mock.GetInitial(Arg.Any<HashSet<string>>())
            .Returns(
                new Dictionary<string, GameState>
                {
                    ["player-1"] = new() { X = 0 },
                    ["player-2"] = new() { X = 0 },
                }
            );
        MockGame.Mock.DoAction(Arg.Any<Dictionary<string, GameAction>>()).Returns([]);
        MockGame.Mock.IsGameOver().Returns(false, true);

        await room.RunRoom();

        await secondSocket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        Assert.That(room.PlayerIds, Is.EquivalentTo(["player-1"]));
        MockGame.Mock.Received(1).DoAction(
            Arg.Is<Dictionary<string, GameAction>>(actions => actions.Count == 1 && actions["player-1"].Y == 7)
        );
    }

    [Test]
    public async Task RunRoom_SendTimeoutIsResetForEachConnection()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger, null, 20);
        var firstSocket = Substitute.For<WebSocket>();
        var secondSocket = Substitute.For<WebSocket>();
        firstSocket.State.Returns(WebSocketState.Open);
        secondSocket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(2);
        var sendTokenStates = new ConcurrentBag<bool>();
        var receiveTokenStates = new ConcurrentBag<bool>();
        var sendCount = 0;
        var receiveCount = 0;

        foreach (var socket in new[] { firstSocket, secondSocket })
        {
            socket
                .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(async callInfo =>
                {
                    sendTokenStates.Add(((CancellationToken)callInfo[3]).IsCancellationRequested);
                    if (Interlocked.Increment(ref sendCount) == 1)
                    {
                        await Task.Delay(100);
                    }
                });
            socket
                .ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>())
                .Returns(async callInfo =>
                {
                    receiveTokenStates.Add(((CancellationToken)callInfo[1]).IsCancellationRequested);
                    if (Interlocked.Increment(ref receiveCount) == 1)
                    {
                        await Task.Delay(100);
                    }

                    return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true);
                });
        }

        room.AddPlayer("player-1", new(firstSocket, channel.Writer));
        room.AddPlayer("player-2", new(secondSocket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState>
        {
            ["player-1"] = new() { X = 0 },
            ["player-2"] = new() { X = 0 },
        });

        await room.RunRoom();

        Assert.That(sendTokenStates, Has.Count.EqualTo(2));
        Assert.That(sendTokenStates, Has.All.False);
        Assert.That(receiveTokenStates, Has.Count.EqualTo(2));
        Assert.That(receiveTokenStates, Has.All.False);
    }

    [Test]
    public async Task RunRoom_ReceiveWebSocketExceptionRemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        socket.ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>()).ThrowsAsync(new WebSocketException("receive failed"));

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
    }

    [Test]
    public void RoomReportsFullAndPlayerIds()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger);
        var socket = Substitute.For<WebSocket>();
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        room.AddPlayer("player-2", new(socket, channel.Writer));

        Assert.That(room.IsFull, Is.True);
        Assert.That(room.IsStarted, Is.False);
        Assert.That(room.PlayerIds, Is.EquivalentTo(["player-1", "player-2"]));
    }

    [Test]
    public async Task RunRoom_UpdatesRenderableWatcher()
    {
        var logger = Substitute.For<ILogger>();
        var watcher = Substitute.For<IRenderableWatcher>();
        var room = new GameRoom<MockGame, GameState, GameAction>(2, logger, watcher);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);
        room.AddPlayer("player-1", new(Substitute.For<WebSocket>(), channel.Writer));
        MockGame.Mock.IsGameOver().Returns(true);

        await room.RunRoom();

        watcher.Received(1).SetCurrentRenderables(Arg.Any<List<GameRenderable>>());
    }

    [Test]
    public void RenaOptions_TurnTimeout_DefaultsToMilliseconds()
    {
        var options = new RenaOptions();

        Assert.That(options.TurnTimeoutMilliseconds, Is.EqualTo(400));
    }
}
