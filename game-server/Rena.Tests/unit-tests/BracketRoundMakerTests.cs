// AI contribution: No substantial AI-generated code

using LanguageExt;
using Rena.Server.RoundMaker;

namespace Rena.Tests.Unit;

[TestFixture]
public class BracketRoundMakerTests
{
    private List<string> _validStartRoundPlayers;

    [SetUp]
    public void Setup()
    {
        _validStartRoundPlayers = [.. Enumerable.Range(0, 16).Select(i => i.ToString())];
    }

    [TearDown]
    public void TearDown()
    {
        _validStartRoundPlayers = null!;
    }

    [Test]
    public void TestValidStartRoundPlayers_CompletesAllRounds()
    {
        BracketRoundMaker roundMaker = new(_validStartRoundPlayers, 2, 1);
        int previousCount = -1;
        while (true)
        {
            List<Match>? matchesToPlay = roundMaker.GetNextRound();
            if (matchesToPlay == null)
                break;

            if (previousCount != -1)
            {
                Assert.That(matchesToPlay, Has.Count.EqualTo(previousCount / 2));
            }
            previousCount = matchesToPlay.Count;
            matchesToPlay.ForEach(match => roundMaker.SetMatchResult(match, [.. match.Participants]));
        }
    }

    [Test]
    public void TestValidStartRoundPlayers_CreatesContiguousMatchNumbers()
    {
        BracketRoundMaker roundMaker = new(_validStartRoundPlayers, 4, 1);
        List<List<Match>> rounds = new((int)Math.Log2(_validStartRoundPlayers.Count / 4));
        while (true)
        {
            List<Match>? matchesToPlay = roundMaker.GetNextRound();
            if (matchesToPlay == null)
                break;
            matchesToPlay.ForEach(match => roundMaker.SetMatchResult(match, [.. match.Participants]));

            rounds.Add(matchesToPlay);
        }

        int previousMatchNumber = -1;
        rounds.ForEach(round =>
            round.ForEach(match =>
            {
                Assert.That(match.Number, Is.EqualTo(previousMatchNumber + 1));
                previousMatchNumber++;
            })
        );
    }

    [Test]
    public void TestOneMatchTournament_CompletesAllRounds()
    {
        BracketRoundMaker roundMaker = new(["1", "2"], 2, 1);
        List<Match> matches = roundMaker.GetNextRound()!;
        Assert.That(matches, Has.Count.EqualTo(1));
        roundMaker.SetMatchResult(matches[0], [.. matches[0].Participants]);
        Assert.That(roundMaker.GetNextRound(), Is.Null);
    }

    [Test]
    public void TestInvalidStartRoundPlayers_ThrowsException()
    {
        List<string> threePlayersIds = ["1", "2", "3"];
        Assert.Throws<ArgumentException>(() => new BracketRoundMaker(threePlayersIds, 2, 1));
    }

    [Test]
    public void TestInvalidPlayersPerGame_ThrowsException()
    {
        List<string> threePlayersIds = ["1", "2", "3"];
        Assert.Throws<ArgumentException>(() => new BracketRoundMaker(threePlayersIds, 3, 1));
    }

    [Test]
    public void TestNoPlayers_ThrowsException()
    {
        List<string> noPlayers = [];
        Assert.Throws<ArgumentException>(() => new BracketRoundMaker(noPlayers, 2, 1));
        Assert.Throws<ArgumentException>(() => new BracketRoundMaker(_validStartRoundPlayers, 0, 1));
    }

    [Test]
    public void TestGetingNextRound_ThrowsWhenRoundNotOver()
    {
        BracketRoundMaker roundMaker = new(_validStartRoundPlayers, 2, 1);
        roundMaker.GetNextRound();
        // We won't set the match results
        Assert.Throws<InvalidOperationException>(() => roundMaker.GetNextRound());
    }

    [Test]
    public void TestSetMatchForNonRoundGame_ThrowsException()
    {
        BracketRoundMaker roundMaker = new(_validStartRoundPlayers, 2, 1);
        List<Match> matches = roundMaker.GetNextRound()!;
        matches.ForEach(match => roundMaker.SetMatchResult(match, [.. match.Participants]));

        roundMaker.GetNextRound();
        Assert.Throws<ArgumentException>(() => roundMaker.SetMatchResult(matches[0], [.. matches[0].Participants]));
    }
}
