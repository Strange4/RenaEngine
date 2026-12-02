// AI contribution: No substantial AI-generated code

namespace Rena.Server.RoundMaker;

internal interface IGameRoundMaker
{
    // A list of games where a game is a list of players in that game.
    // Null if there is no next game
    public List<Match>? GetNextRound();
    public void SetMatchResult(Match match, List<string> winnersInOrder);
}

internal record Match(int Number, IReadOnlyList<string> Participants);
