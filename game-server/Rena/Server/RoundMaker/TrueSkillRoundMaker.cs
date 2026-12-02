// AI contribution: No substantial AI-generated code

using LanguageExt;
using Moserware.Skills;

namespace Rena.Server.RoundMaker;

internal class TrueSkillRoundMaker : IGameRoundMaker
{
    private readonly Dictionary<string, Rating> _playersToRatings;
    private readonly int _playersPerGame;
    private int _nextUnusedMatchNumber = 0;
    private int _roundsLeft;
    private readonly Lock _lock = new();

    public TrueSkillRoundMaker(List<string> allPlayerIds, int playersPerGame, int numRounds = 1)
    {
        if (numRounds <= 0)
        {
            throw new ArgumentException("The number of rounds must be a positive integer", nameof(numRounds));
        }
        if (playersPerGame <= 0)
        {
            throw new ArgumentException("The number of players per game must be a positive integer", nameof(playersPerGame));
        }
        if (allPlayerIds.Count == 0)
        {
            throw new ArgumentException("The number of players ids must be a positive integer", nameof(allPlayerIds));
        }
        if (allPlayerIds.Count % playersPerGame != 0)
        {
            throw new ArgumentException("The number of players must be divisible by the number of players per game", nameof(allPlayerIds));
        }
        this._playersPerGame = playersPerGame;
        this._playersToRatings = allPlayerIds.ToDictionary(id => id, _ => GameInfo.DefaultGameInfo.DefaultRating);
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
            List<string> orderedPlayers = [.. this._playersToRatings.OrderBy(kvp => -kvp.Value.Mean).Select(kvp => kvp.Key)];
            List<Match> matches =
            [
                .. orderedPlayers
                    .Chunk(this._playersPerGame)
                    .Select(participants =>
                    {
                        Match match = new(this._nextUnusedMatchNumber, [.. participants]);
                        this._nextUnusedMatchNumber++;
                        return match;
                    }),
            ];

            return matches;
        }
    }

    public void SetMatchResult(Match match, List<string> winnersInOrder)
    {
        lock (this._lock)
        {
            IEnumerable<IDictionary<string, Rating>> playerTeams = winnersInOrder.Select(id => new Dictionary<string, Rating>()
            {
                { id, this._playersToRatings[id] },
            });
            int[] order = [.. Enumerable.Range(1, playerTeams.Length())];
            IDictionary<string, Rating> ratings = TrueSkillCalculator.CalculateNewRatings(GameInfo.DefaultGameInfo, playerTeams, order);

            foreach ((string id, Rating rating) in ratings)
            {
                this._playersToRatings[id] = rating;
            }
        }
    }
}
