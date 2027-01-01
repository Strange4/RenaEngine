// AI contribution: Below 50% AI-generated
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ProtoBuf;
using Rena.Server;
using Rena.Server.DockerManager;

namespace Rena.Tests.Integration;

[TestFixture]
public class GameSocketTests
{
    private WebApplication _app;
    private HttpClient _client;
    private SignalingTimeProvider _signalingTimeProvider = null!;
    private IDockerService _dockerService = null!;

    private static WebApplication BuildTestServer(out SignalingTimeProvider signalingTimeProvider, out IDockerService dockerService)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [] });

        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                { "RenaOptions:TSProtoPath", "TESTING" },
                { "RenaOptions:RoomSize", "1" },
                { "RenaOptions:TurnTimeoutMilliseconds", "400" },
            }
        );
        builder.SetRenaServices<TestGame, GameState, GameAction>();

        var mockDockerService = Substitute.For<IDockerService>();
        dockerService = mockDockerService;
        builder.Services.RemoveAll<IDockerService>();
        builder.Services.AddSingleton<IDockerService>(sp => mockDockerService);

        var timeProvider = new FakeTimeProvider();
        signalingTimeProvider = new SignalingTimeProvider(timeProvider);
        builder.Services.AddSingleton<TimeProvider>(signalingTimeProvider);

        var app = builder.Build();

        app.UseRenaEndpoints<TestGame, GameState, GameAction>();

        return app;
    }

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _app = BuildTestServer(out _signalingTimeProvider, out _dockerService);
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private static async Task<byte[]> ReceiveBytesFromSocket(WebSocket socket)
    {
        var receiveBuffer = new byte[1024];
        using var ms = new MemoryStream();
        WebSocketReceiveResult receiveResult;

        do
        {
            receiveResult = await socket.ReceiveAsync(new ArraySegment<byte>(receiveBuffer), CancellationToken.None);

            if (receiveResult.MessageType == WebSocketMessageType.Close)
                break;

            await ms.WriteAsync(receiveBuffer.AsMemory(0, receiveResult.Count));
        } while (!receiveResult.EndOfMessage);

        return ms.ToArray();
    }

    private static async Task<GameState> ReceiveStateFromSocket(WebSocket socket)
    {
        return Serializer.Deserialize<GameState>(await ReceiveBytesFromSocket(socket));
    }

    private static async Task<WebSocketReceiveResult> WaitForClose(WebSocket webSocket, CancellationToken cancellationToken = default)
    {
        var receiveBuffer = new byte[1024];
        WebSocketReceiveResult receiveResult;
        do
        {
            receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(receiveBuffer), cancellationToken);
        } while (receiveResult.MessageType != WebSocketMessageType.Close);

        return receiveResult;
    }

    private sealed class SignalingTimeProvider(FakeTimeProvider inner) : TimeProvider
    {
        private readonly Lock _timerSignalLock = new();
        private TaskCompletionSource _timerScheduled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();

        public override long GetTimestamp() => inner.GetTimestamp();

        public override long TimestampFrequency => inner.TimestampFrequency;

        public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            ITimer timer = inner.CreateTimer(callback, state, dueTime, period);
            lock (_timerSignalLock)
            {
                _timerScheduled.TrySetResult();
            }

            return timer;
        }

        public void ResetTimerSignal()
        {
            lock (_timerSignalLock)
            {
                _timerScheduled = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        public Task WaitForTimerScheduledAsync(CancellationToken cancellationToken)
        {
            lock (_timerSignalLock)
            {
                return _timerScheduled.Task.WaitAsync(cancellationToken);
            }
        }

        public void Advance(TimeSpan amount) => inner.Advance(amount);
    }

    [Test]
    public async Task StartupBuildHouseBotImage_FailsAndGetsCaughtWhenServiceFails()
    {
        _dockerService.ClearReceivedCalls();
        _dockerService
            .CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Throws(new TimeoutException());
        bool success = await RenaServer<TestGame, GameState, GameAction>.BuildHouseBotImage(
            _app,
            new RenaOptions() { HouseBotZipPath = "path/file.zip", HouseBotDockerfile = "path/file.dockerfile" }
        );
        Assert.That(success, Is.False);
        await _dockerService
            .Received(1)
            .CreateOrReplaceImageAsync(Arg.Is("host-bot-image-id"), Arg.Is("path/file.zip"), Arg.Is("path/file.dockerfile"), Arg.Is("typescript"));
    }

    [Test]
    public async Task StartupBuildHouseBotImage_FailsAndGetsCaughtWhenBadArguments()
    {
        _dockerService.ClearReceivedCalls();
        _dockerService
            .CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Throws(new ArgumentException());
        bool success = await RenaServer<TestGame, GameState, GameAction>.BuildHouseBotImage(
            _app,
            new RenaOptions() { HouseBotZipPath = "path/file.zip", HouseBotDockerfile = "path/file.dockerfile" }
        );
        Assert.That(success, Is.False);
        await _dockerService
            .Received(1)
            .CreateOrReplaceImageAsync(Arg.Is("host-bot-image-id"), Arg.Is("path/file.zip"), Arg.Is("path/file.dockerfile"), Arg.Is("typescript"));
    }

    [Test]
    public async Task StartupBuildHouseBotImage_SuccessTest()
    {
        _dockerService.ClearReceivedCalls();
        _dockerService.CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns("host-bot-id");
        bool success = await RenaServer<TestGame, GameState, GameAction>.BuildHouseBotImage(
            _app,
            new RenaOptions() { HouseBotZipPath = "path/file.zip", HouseBotDockerfile = "path/file.dockerfile" }
        );
        Assert.That(success, Is.True);
        await _dockerService
            .Received(1)
            .CreateOrReplaceImageAsync(Arg.Is("host-bot-image-id"), Arg.Is("path/file.zip"), Arg.Is("path/file.dockerfile"), Arg.Is("typescript"));
    }

    [Test]
    public async Task GameConnectEndpoint_SendJoinAndEnds()
    {
        var playerId1 = "player-123";
        var socketClient = _app.GetTestServer().CreateWebSocketClient();
        var wsUri1 = new Uri($"ws://localhost/game/connect/test/{playerId1}");

        var webSocket1 = await socketClient.ConnectAsync(wsUri1, CancellationToken.None);

        Assert.That(webSocket1.State, Is.EqualTo(WebSocketState.Open));

        GameState serverResponse1 = await ReceiveStateFromSocket(webSocket1);

        Assert.That(serverResponse1.X, Is.EqualTo(0));

        GameAction winAction = new() { Y = 7 };
        using var ms = new MemoryStream();
        Serializer.Serialize(ms, winAction);

        await webSocket1.SendAsync(ms.ToArray(), WebSocketMessageType.Binary, true, CancellationToken.None);

        WebSocketReceiveResult result1 = await WaitForClose(webSocket1);

        Assert.That(result1.MessageType, Is.EqualTo(WebSocketMessageType.Close));

        Assert.That(webSocket1.State, Is.EqualTo(WebSocketState.CloseReceived));
    }

    [Test]
    public async Task GameConnectEndpoint_ClosesSocketWhenPlayerActionTimesOut()
    {
        var playerId = "slow-player-123";
        var socketClient = _app.GetTestServer().CreateWebSocketClient();
        var wsUri = new Uri($"ws://localhost/game/connect/test/{playerId}");
        var webSocket = await socketClient.ConnectAsync(wsUri, CancellationToken.None);

        await ReceiveStateFromSocket(webSocket);

        using var actionStream = new MemoryStream();
        Serializer.Serialize(actionStream, new GameAction { Y = 7 });
        byte[] actionBytes = actionStream.ToArray();

        _signalingTimeProvider.ResetTimerSignal();
        await webSocket.SendAsync(new ArraySegment<byte>(actionBytes, 0, 1), WebSocketMessageType.Binary, false, CancellationToken.None);

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(3));
        await _signalingTimeProvider.WaitForTimerScheduledAsync(timeout.Token);
        _signalingTimeProvider.Advance(TimeSpan.FromMilliseconds(500));

        WebSocketReceiveResult result = await WaitForClose(webSocket, timeout.Token);

        Assert.That(result.MessageType, Is.EqualTo(WebSocketMessageType.Close));
        Assert.That(result.CloseStatus, Is.EqualTo(WebSocketCloseStatus.EndpointUnavailable));
        Assert.That(webSocket.State, Is.EqualTo(WebSocketState.CloseReceived));
    }

    [Test]
    public async Task GameConnectEndpoint_ClosedWhenServerShutsDown()
    {
        var tempApp = BuildTestServer(out _, out _);
        await tempApp.StartAsync();
        var tempClient = tempApp.GetTestClient();
        var playerId1 = "player-123";
        var socketClient = tempApp.GetTestServer().CreateWebSocketClient();
        var wsUri1 = new Uri($"ws://localhost/game/connect/test/{playerId1}");

        var webSocket1 = await socketClient.ConnectAsync(wsUri1, CancellationToken.None);

        Assert.That(webSocket1.State, Is.EqualTo(WebSocketState.Open));

        GameState serverResponse1 = await ReceiveStateFromSocket(webSocket1);
        Assert.That(serverResponse1.X, Is.EqualTo(0));

        await tempApp.StopAsync();

        WebSocketReceiveResult result1 = await WaitForClose(webSocket1);

        Assert.That(result1.MessageType, Is.EqualTo(WebSocketMessageType.Close));

        Assert.That(webSocket1.State, Is.EqualTo(WebSocketState.CloseReceived));

        tempClient?.Dispose();
        if (tempApp is not null)
        {
            await tempApp.DisposeAsync();
        }
    }
}
