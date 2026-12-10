// AI contribution: No substantial AI-generated code

using System.Numerics;

namespace Rena.Server.RoundMaker;

internal class BracketRoundMaker : IGameRoundMaker
{
    private readonly Dictionary<int, List<string>> _results = [];
    private List<Match> _currentRoundMatches;
    private int _roundStartNumber;
    private readonly int _playersPerGame;
    private RoundMakerState _currentState;
    private readonly Lock _lock = new();

    public BracketRoundMaker(List<string> allPlayerIds, int playersPerGame, int? seed = null)
    {
        if (playersPerGame <= 0 || allPlayerIds.Count == 0)
        {
            throw new ArgumentException("The number of players per game and the number of players in the bracket must be greater than 0");
        }
        if (playersPerGame % 2 != 0)
        {
            throw new ArgumentException("The number of players per game must be divisible by 2");
        }
        if (allPlayerIds.Count % playersPerGame != 0)
        {
            throw new ArgumentException("The number of players needs to be divisible by the number of players per game");
        }
        if (!BitOperations.IsPow2(allPlayerIds.Count / playersPerGame))
        {
            throw new ArgumentException("The number of players divided by the players per game must be a power of 2", nameof(allPlayerIds));
        }

        string[] shuffledPlayers = [.. allPlayerIds];
        Random random = seed == null ? new Random() : new Random((int)seed);
        random.Shuffle(shuffledPlayers);

        this._currentRoundMatches = [.. shuffledPlayers.Chunk(playersPerGame).Select((playerIds, index) => new Match(index, [.. playerIds]))];

        this._roundStartNumber = 0;
        this._currentState = RoundMakerState.NotStarted;
        this._playersPerGame = playersPerGame;
    }

    public List<Match>? GetNextRound()
    {
        lock (this._lock)
        {
            if (this._currentState == RoundMakerState.InProgress)
            {
                throw new InvalidOperationException("Can't request the next round before the current one is finished");
            }

            if (this._currentState == RoundMakerState.NotStarted)
            {
                this._currentState = RoundMakerState.InProgress;
                return [.. this._currentRoundMatches];
            }

            if (this._currentRoundMatches.Count == 1)
            {
                return null;
            }
            List<Match> nextRoundMatches = new(this._currentRoundMatches.Count / 2);
            int half = this._playersPerGame / 2;
            int nextRoundStartNumber = this._roundStartNumber + this._currentRoundMatches.Count;

            for (int i = 0; i < this._currentRoundMatches.Count; i += 2)
            {
                List<string> participants = [.. this._results[i].Take(half).Concat(this._results[i + 1].Take(half))];
                nextRoundMatches.Add(new Match(nextRoundStartNumber + (i / 2), participants));
            }

            this._roundStartNumber = nextRoundStartNumber;
            this._currentRoundMatches = nextRoundMatches;
            this._currentState = RoundMakerState.InProgress;
            this._results.Clear();
            return [.. nextRoundMatches];
        }
    }

    public void SetMatchResult(Match match, List<string> winnersInOrder)
    {
        lock (this._lock)
        {
            if (this._currentState == RoundMakerState.NotStarted)
            {
                throw new ArgumentException("This match hasn't started yet");
            }
            int index = match.Number - this._roundStartNumber;
            if (index < 0 || index >= this._currentRoundMatches.Count)
            {
                throw new ArgumentException("This match is not part of the current round");
            }
            if (!match.Participants.ToHashSet().SetEquals(this._currentRoundMatches[index].Participants))
            {
                throw new ArgumentException("The participants inside the match must be same as when the match was created");
            }
            if (winnersInOrder.Count != this._playersPerGame || !winnersInOrder.ToHashSet().SetEquals(this._currentRoundMatches[index].Participants))
            {
                throw new ArgumentException("The winner order must list every player of the match exactly once", nameof(winnersInOrder));
            }

            if (!this._results.TryAdd(index, winnersInOrder))
            {
                throw new ArgumentException("This match result has already been set", nameof(match));
            }

            if (this._currentRoundMatches.Count == this._results.Count)
            {
                this._currentState = RoundMakerState.Finished;
            }
        }
    }

    private enum RoundMakerState
    {
        NotStarted,
        InProgress,
        Finished,
    }
}
