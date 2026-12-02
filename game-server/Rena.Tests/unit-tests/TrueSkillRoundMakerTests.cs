// AI contribution: Below 50% AI-generated

using Rena.Server.RoundMaker;

namespace Rena.Tests.Unit;

[TestFixture]
public class TrueSkillRoundMakerTests
{
    [Test]
    public void GivenACompletedMatch_WhenGettingAnotherRound_ThenWinnerIsRankedWithOtherWinners()
    {
        TrueSkillRoundMaker roundMaker = new(["winner1", "loser1", "winner2", "loser2"], 2, numRounds: 2);
        List<Match> round1 = roundMaker.GetNextRound()!;

        roundMaker.SetMatchResult(round1[0], ["winner1", "loser1"]);
        roundMaker.SetMatchResult(round1[1], ["winner2", "loser2"]);
        List<Match> nextRound = roundMaker.GetNextRound()!;

        Assert.That(nextRound, Has.Count.EqualTo(2));
        Assert.That(nextRound[0].Participants, Is.EqualTo(new[] { "winner1", "winner2" }));
    }

    [Test]
    public void GivenARoundLimit_WhenThatManyRoundsHaveBeenPlayed_ThenThereIsNoNextRound()
    {
        TrueSkillRoundMaker roundMaker = new(["player-1", "player-2", "player-3", "player-4"], 2, numRounds: 2);

        List<Match> firstRound = roundMaker.GetNextRound()!;
        firstRound.ForEach(match => roundMaker.SetMatchResult(match, [.. match.Participants]));
        List<Match> secondRound = roundMaker.GetNextRound()!;
        secondRound.ForEach(match => roundMaker.SetMatchResult(match, [.. match.Participants]));

        Assert.That(firstRound.Select(match => match.Number), Is.EqualTo([0, 1]));
        Assert.That(secondRound.Select(match => match.Number), Is.EqualTo([2, 3]));
        Assert.That(roundMaker.GetNextRound(), Is.Null);
    }

    [Test]
    public void GivenNoPlayers_WhenCreatingRoundMaker_ThenArgumentExceptionIsThrown()
    {
        Assert.Throws<ArgumentException>(() => new TrueSkillRoundMaker([], 2));
    }

    [Test]
    public void GivenNonPositivePlayersPerGame_WhenCreatingRoundMaker_ThenArgumentExceptionIsThrown()
    {
        Assert.Throws<ArgumentException>(() => new TrueSkillRoundMaker(["player-1"], 0));
    }

    [Test]
    public void GivenPlayerCountNotDivisibleByGameSize_WhenCreatingRoundMaker_ThenArgumentExceptionIsThrown()
    {
        Assert.Throws<ArgumentException>(() => new TrueSkillRoundMaker(["player-1", "player-2", "player-3"], 2));
    }
}
