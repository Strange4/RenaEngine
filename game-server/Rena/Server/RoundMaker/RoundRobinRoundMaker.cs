// AI contribution: No substantial AI-generated code

namespace Rena.Server.RoundMaker;

internal class RoundRobin1v1RoundMaker : IGameRoundMaker
{
    private readonly List<string> _playerIds;
    private int _roundsLeft;
    private int _nextUnusedMatchNumber = 0;
    private readonly Lock _lock = new();

    public RoundRobin1v1RoundMaker(List<string> allPlayerIds, int numRounds = 1)
    {
        if (numRounds <= 0)
        {
            throw new ArgumentException("The number of rounds must be a positive integer", nameof(numRounds));
        }
        if (allPlayerIds.Count < 2)
        {
            throw new ArgumentException("The number of players must be at least 2", nameof(allPlayerIds));
        }
        this._playerIds = [.. allPlayerIds];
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
                    matches.Add(new Match(this._nextUnusedMatchNumber, [this._playerIds[i], this._playerIds[j]]));
                    this._nextUnusedMatchNumber++;
                }
            }
            return matches;
        }
    }

    public void SetMatchResult(Match match, List<string> winnersInOrder)
    {
        if (!match.Participants.ToHashSet().SetEquals(winnersInOrder) || winnersInOrder.Count != 2)
        {
            throw new ArgumentException("The winners must have all the participants of the match and it must be of size 2", nameof(match));
        }
    }
}
