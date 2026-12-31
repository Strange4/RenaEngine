// AI contribution: Below 50% AI-generated
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Rena.Server.DockerManager;
using Rena.Server.GameSockets;
using Rena.Server.Rendering;

namespace Rena.Tests.Unit;

[TestFixture]
public class MatchMakerTests
{
    private IDockerService _dockerService;
    private MatchMaker<MockGame, GameState, GameAction> _matchMaker = null!;

    private const string ImageId = "host-bot-image-id";
    private const string CodeZipPath = "/test/host-bot.zip";
    private const string DockerfilePath = "/test/Dockerfile";

    [SetUp]
    public void BeforeEach()
    {
        _dockerService = Substitute.For<IDockerService>();

        _matchMaker = new MatchMaker<MockGame, GameState, GameAction>(
            _dockerService,
            Substitute.For<ILogger<MatchMaker<MockGame, GameState, GameAction>>>(),
            Options.Create(new RenaOptions { ServerPort = 5000 }),
            Substitute.For<IReplayManager>(),
            TimeProvider.System
        );

        _dockerService
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>())
            .Returns(LanguageExt.Prelude.unit);
    }

    private async Task BuildImage()
    {
        _dockerService
            .CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(new LanguageExt.Common.Result<string>(ImageId));

        await _matchMaker.BuildHostBotImage(ImageId, CodeZipPath, DockerfilePath, "typescript");
    }

    [Test]
    public async Task BuildHostBotImage_CallsDockerServiceWithCorrectArguments()
    {
        _dockerService
            .CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(new LanguageExt.Common.Result<string>(ImageId));

        await _matchMaker.BuildHostBotImage(ImageId, CodeZipPath, DockerfilePath, "typescript");

        await _dockerService
            .Received(1)
            .CreateOrReplaceImageAsync(Arg.Is(ImageId), Arg.Is(CodeZipPath), Arg.Is(DockerfilePath), Arg.Is("typescript"));
    }

    [Test]
    public void BuildHostBotImage_WhenDockerFails_ThrowsException()
    {
        var exception = new Exception("Failed to build Docker image");

        _dockerService
            .CreateOrReplaceImageAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(new LanguageExt.Common.Result<string>(exception));

        Assert.ThrowsAsync<Exception>(async () => await _matchMaker.BuildHostBotImage(ImageId, CodeZipPath, DockerfilePath, "typescript"));
    }

    [Test]
    public async Task GetTestRoom_NewPlayer_CreatesRoom()
    {
        await this.BuildImage();

        var roomResult = await _matchMaker.GetTestRoom("player-1", 2);
        Assert.That(roomResult.IsSuccess, Is.True);
        var room = roomResult.Value;
        Assert.That(room, Is.Not.Null);
        Assert.That(room.IsStarted, Is.False);
    }

    [Test]
    public async Task GetTestRoom_ExistingPlayer_ReturnsSameRoom()
    {
        await this.BuildImage();

        var firstRoomResult = await _matchMaker.GetTestRoom("player-1", 2);
        Assert.That(firstRoomResult.IsSuccess, Is.True);
        var firstRoom = firstRoomResult.Value;

        var secondRoomResult = await _matchMaker.GetTestRoom("player-1", 2);
        Assert.That(secondRoomResult.IsSuccess, Is.True);
        var secondRoom = secondRoomResult.Value;

        Assert.That(secondRoom, Is.SameAs(firstRoom));

        await _dockerService
            .Received(1)
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }

    [Test]
    public async Task GetTestRoom_DifferentPlayers_CreatesDifferentRooms()
    {
        await this.BuildImage();

        var room1 = await _matchMaker.GetTestRoom("player-1", 2);
        var room2 = await _matchMaker.GetTestRoom("player-2", 2);

        Assert.That(room1, Is.Not.SameAs(room2));

        await _dockerService
            .Received(2)
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }

    [TestCase(1, 0)]
    [TestCase(2, 1)]
    [TestCase(3, 2)]
    [TestCase(4, 3)]
    public async Task GetTestRoom_CreatesCorrectNumberOfBots(int numPlayers, int expectedBotCount)
    {
        await this.BuildImage();

        await _matchMaker.GetTestRoom("player-1", numPlayers);

        await _dockerService
            .Received(expectedBotCount)
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Is(ImageId), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }

    [Test]
    public async Task GetTestRoom_CreatesBotWithCorrectEnvironmentVariables()
    {
        await this.BuildImage();

        await _matchMaker.GetTestRoom("player-1", 2);
        Guid throwAway = new();
        _ = await _dockerService
            .Received(1)
            .CreateAndStartContainerWithIdAsync(
                Arg.Is<string>(id => Guid.TryParseExact(id, "N", out throwAway)),
                Arg.Is(ImageId),
                Arg.Is<LanguageExt.Option<IDictionary<string, string>>>(env =>
                    env.IfNone(() => new Dictionary<string, string>()).ContainsKey("URL")
                    && env.IfNone(() => new Dictionary<string, string>())["URL"].StartsWith("http://host.docker.internal:5000/game/connect/test/")
                )
            );
    }

    [Test]
    public async Task GetTestRoom_WhenContainerCreationFails_ThrowsException()
    {
        await this.BuildImage();

        var exception = new Exception("Failed to create container");

        _dockerService
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>())
            .Returns(Task.FromResult(new LanguageExt.Common.Result<LanguageExt.Unit>(exception)));

        Assert.ThrowsAsync<Exception>(async () => await _matchMaker.GetTestRoom("player-1", 2));
    }

    [Test]
    public async Task GetTestRoom_WhenPlayerDisconnect_StopRoomCreationForHostBots()
    {
        await this.BuildImage();
        var botId = "";
        _dockerService
            .CreateAndStartContainerWithIdAsync(
                Arg.Do<string>(id => botId = id),
                Arg.Any<string>(),
                Arg.Any<LanguageExt.Option<IDictionary<string, string>>>()
            )
            .Returns(Task.FromResult(new LanguageExt.Common.Result<LanguageExt.Unit>(LanguageExt.Prelude.unit)));
        var playerId = "player-1";
        await _matchMaker.GetTestRoom(playerId, 2);
        await _dockerService
            .Received(1)
            .CreateAndStartContainerWithIdAsync(Arg.Is(botId), Arg.Is(ImageId), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
        // GameRoomManager Unregister is called on both the player and the host bot
        _matchMaker.RemovePlayer(playerId);
        _matchMaker.RemovePlayer(botId);
        var roomResult = await _matchMaker.GetTestRoom(botId, 2);
        Assert.That(roomResult.IsSuccess, Is.False, "When player disconnects and host bot joins, expected failure");
        Assert.That(roomResult.Exception, Is.TypeOf<ArgumentException>(), "Expected ArgumentException when player disconnects and host bot joins");

        await _dockerService
            .Received(1) // Would be 2 if matchmaker didn't stop room creation for host bots when player disconnects
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Is(ImageId), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }

    [Test]
    public async Task GetTestRoom_ReusesExistingContainer_WhenAvailable()
    {
        await this.BuildImage();
        string botId = "";
        _dockerService
            .CreateAndStartContainerWithIdAsync(
                Arg.Do<string>(id => botId = id),
                Arg.Any<string>(),
                Arg.Any<LanguageExt.Option<IDictionary<string, string>>>()
            )
            .Returns(LanguageExt.Prelude.unit);
        _dockerService.StartContainerWithIdAsync(Arg.Any<string>()).Returns(LanguageExt.Prelude.unit);
        var room1 = await _matchMaker.GetTestRoom("player-1", 2);
        Assert.That(room1.IsSuccess, Is.True);

        // If the player isn't removed from the test room, StartContainerWithIdAsync will not be called
        // and CreateAndStartContainerWithIdAsync will be called again for the new player
        _matchMaker.RemovePlayer(botId);
        var room2 = await _matchMaker.GetTestRoom("player-2", 2);
        Assert.That(room2.IsSuccess, Is.True);

        await _dockerService.Received(1).StartContainerWithIdAsync(Arg.Is(botId));
        await _dockerService
            .Received(1)
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }

    [Test]
    public async Task GetTestRoom_WhenReusedContainerFailsToStart_CreateNewContainer()
    {
        await this.BuildImage();
        string botId = "";
        _dockerService
            .CreateAndStartContainerWithIdAsync(
                Arg.Do<string>(id => botId = id),
                Arg.Any<string>(),
                Arg.Any<LanguageExt.Option<IDictionary<string, string>>>()
            )
            .Returns(LanguageExt.Prelude.unit);
        var room1 = await _matchMaker.GetTestRoom("player-1", 2);
        Assert.That(room1.IsSuccess, Is.True);
        _matchMaker.RemovePlayer(botId);

        // Even though the player is removed, the reused container fails to start,
        // so a new container should be created and the old container should be deleted
        var exception = new Exception("Failed to start container");
        _dockerService.StartContainerWithIdAsync(Arg.Is(botId)).Returns(Task.FromResult(new LanguageExt.Common.Result<LanguageExt.Unit>(exception)));

        // Save the botId of the first container before the next call to GetTestRoom, since it will be overwritten
        string firstBotId = botId;
        var room2 = await _matchMaker.GetTestRoom("player-2", 2);
        Assert.That(room2.IsSuccess, Is.True);

        await _dockerService.Received(1).StartContainerWithIdAsync(Arg.Is(firstBotId));
        await _dockerService.Received(1).DeleteContainerWithIdAsync(Arg.Is(firstBotId));
        await _dockerService
            .Received(2)
            .CreateAndStartContainerWithIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<LanguageExt.Option<IDictionary<string, string>>>());
    }
}
