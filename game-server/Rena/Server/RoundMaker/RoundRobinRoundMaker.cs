// AI contribution: No substantial AI-generated code

namespace Rena.Server.RoundMaker;

internal class RoundRobinRoundMaker : IGameRoundMaker
{
    private readonly List<string> _playerIds;
    private int _roundsLeft;
    private readonly Lock _lock = new();

    public RoundRobinRoundMaker(List<string> playerIds, int numRounds = 1)
    {
        if (numRounds <= 0)
        {
            throw new ArgumentException("The number of rounds must be a positive integer", nameof(numRounds));
        }
        if (playerIds.Count == 0)
        {
            throw new ArgumentException("The number of players must be a postive number", nameof(playerIds));
        }
        this._playerIds = [.. playerIds];
        this._roundsLeft = numRounds;
    }

    public List<Match>? GetNextRound()
    {
        lock (this._lock)
        {
            if (this._roundsLeft == 0)
            {
                return null;
            }
            this._roundsLeft--;
            List<Match> matches = new(this._playerIds.Count * (this._playerIds.Count - 1) / 2);
            for (int i = 0; i < this._playerIds.Count; i++)
            {
                for (int j = i + 1; j < this._playerIds.Count; j++)
                {
                    matches.Add(new Match((i * this._playerIds.Count) + j, [this._playerIds[i], this._playerIds[j]]));
                }
            }
            return matches;
        }
    }

    public void SetMatchResult(Match match, List<string> winnersInOrder)
    {
        // This doesn't do anything since we don't care about the results.
    }
}
