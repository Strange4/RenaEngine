// AI contribution: No substantial AI-generated code
using System.Threading.Channels;
using Rena.Server.Events;

namespace Rena.Tests.Unit;

[TestFixture]
public class RenderableBroadcasterTests
{
    private GameRoomBroadcaster _broadcaster = null!;
    private List<GameRenderable> _dummyChanges = null!;

    [SetUp]
    public void Setup()
    {
        _broadcaster = new GameRoomBroadcaster();
        _dummyChanges =
        [
            new GameRenderable
            {
                Id = "test-1",
                Position = [0, 0],
                AssetPath = "/sprites/test.test",
                Size = [1, 1],
                Rotation = 0,
                Type = RenderableType.MAP,
                Layer = 0,
            },
        ];
    }

    [TearDown]
    public void TearDown()
    {
        _broadcaster = null!;
    }

    [Test]
    public void TestBroadcaster_SameChangesBroadcastedWithNewIndex()
    {
        // Connect then broadcast
        Channel<UpdateMessage> channel = _broadcaster.Connect();
        _broadcaster.SetGameState(_dummyChanges, []);
        Assert.That(channel.Reader.TryRead(out UpdateMessage message1), Is.True);
        _broadcaster.SetGameState(_dummyChanges, []);
        Assert.That(channel.Reader.TryRead(out UpdateMessage message2), Is.True);

        Assert.That(message2.Index, Is.EqualTo(message1.Index + 1));
        _broadcaster.Disconnect(channel);
    }

    [Test]
    public void TestBroadcaster_LateJoinerReceivesLastState()
    {
        // Broadcast then connect
        _broadcaster.SetGameState(_dummyChanges, []);
        Channel<UpdateMessage> channel = _broadcaster.Connect();
        Assert.That(channel.Reader.TryRead(out UpdateMessage change), Is.True);
        Assert.That(change.Events, Has.Count.EqualTo(1));

        _broadcaster.Disconnect(channel);
    }
}
