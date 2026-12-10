// AI contribution: Below 50% AI-generated

using Rena.Server.RoundMaker;

namespace Rena.Tests.Unit;

[TestFixture]
public class RoundRobinRoundMakerTests
{
    [Test]
    public void GivenFourPlayers_WhenGettingFirstRound_ThenEveryPairPlaysOnce()
    {
        RoundRobin1v1RoundMaker roundMaker = new(["player-1", "player-2", "player-3", "player-4"]);

        List<Match> matches = roundMaker.GetNextRound()!;

        List<List<string>> wantedPairs =
        [
            ["player-1", "player-2"],
            ["player-1", "player-3"],
            ["player-1", "player-4"],
            ["player-2", "player-3"],
            ["player-2", "player-4"],
            ["player-3", "player-4"],
        ];

        Assert.That(matches.Select(match => match.Participants), Is.EqualTo(wantedPairs));
    }

    [Test]
    public void GivenTwoConfiguredRounds_WhenRequestingThreeRounds_ThenOnlyTwoRoundsAreReturned()
    {
        RoundRobin1v1RoundMaker roundMaker = new(["player-1", "player-2", "player-3"], numRounds: 2);

        List<Match> firstRound = roundMaker.GetNextRound()!;
        List<Match> secondRound = roundMaker.GetNextRound()!;
        List<Match>? thirdRound = roundMaker.GetNextRound();

        Assert.That(firstRound, Has.Count.EqualTo(3));
        Assert.That(secondRound.Select(match => match.Participants), Is.EqualTo(firstRound.Select(match => match.Participants)));
        Assert.That(thirdRound, Is.Null);
    }

    [Test]
    public void GivenDefaultRoundLimit_WhenGettingAnotherRound_ThenNoFurtherRoundIsReturned()
    {
        RoundRobin1v1RoundMaker roundMaker = new(["player-1", "player-2"]);

        Assert.That(roundMaker.GetNextRound(), Has.Count.EqualTo(1));
        Assert.That(roundMaker.GetNextRound(), Is.Null);
    }

    [Test]
    public void GivenNoPlayers_WhenCreatingRoundMaker_ThenArgumentExceptionIsThrown()
    {
        Assert.Throws<ArgumentException>(() => new RoundRobin1v1RoundMaker([]));
    }

    [Test]
    public void GivenNonPositiveRoundLimit_WhenCreatingRoundMaker_ThenArgumentExceptionIsThrown()
    {
        Assert.Throws<ArgumentException>(() => new RoundRobin1v1RoundMaker(["player-1"], numRounds: 0));
    }
}
