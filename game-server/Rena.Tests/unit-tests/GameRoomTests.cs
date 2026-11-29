using System.Net.WebSockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Rena.Server.GameSockets;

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
        MockGame.Mock.DidNotReceive().DoAction(Arg.Any<Dictionary<string, GameAction>>());
    }

    [Test]
    public async Task RunRoom_RemovingOnlyPlayer_StopsRoom()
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
        await socket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunRoom_PlayerReceiveTimeout_RemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger, null, 400);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Open);
        var channel = Channel.CreateBounded<Utility.Result<bool>>(1);

        socket
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        socket.ReceiveAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
    }

    [Test]
    public async Task RunRoom_ClosedWebSocket_RemovesPlayerAndStopsRoom()
    {
        var logger = Substitute.For<ILogger>();
        var room = new GameRoom<MockGame, GameState, GameAction>(1, logger);
        var socket = Substitute.For<WebSocket>();
        socket.State.Returns(WebSocketState.Closed);
        var channel = Channel.CreateBounded<Rena.Utility.Result<bool>>(1);

        room.AddPlayer("player-1", new(socket, channel.Writer));
        MockGame.Mock.GetInitial(Arg.Any<HashSet<string>>()).Returns(new Dictionary<string, GameState> { ["player-1"] = new() { X = 0 } });

        await room.RunRoom();

        Assert.That(room.IsEmpty, Is.True);
        await socket
            .DidNotReceive()
            .SendAsync(Arg.Any<ArraySegment<byte>>(), Arg.Any<WebSocketMessageType>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public void RenaOptions_TurnTimeout_DefaultsToMilliseconds()
    {
        var options = new Rena.RenaOptions();

        Assert.That(options.TurnTimeoutMilliseconds, Is.EqualTo(400));
    }
}
