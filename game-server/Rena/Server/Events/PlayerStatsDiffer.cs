// AI contribution: No substantial AI-generated code
namespace Rena.Server.Events;

internal class PlayerStatsDiffer
{
    public static PlayerStatsDiff? GetDiff(PlayerStatistics? oldStat, PlayerStatistics newStat)
    {
        if (oldStat == null)
        {
            return new()
            {
                Score = newStat.Score,
                Color = newStat.Color,
                OtherStats = newStat.OtherStats,
            };
        }
        int? scoreDiff = null;
        string? colorDiff = null;
        Dictionary<string, string>? otherStatsDiff = DiffOtherStats(oldStat.OtherStats, newStat.OtherStats);

        if (oldStat.Score != newStat.Score)
            scoreDiff = newStat.Score;
        if (oldStat.Color != newStat.Color)
            colorDiff = newStat.Color;

        bool noChange = scoreDiff == null && colorDiff == null && otherStatsDiff == null;
        if (noChange)
            return null;

        return new()
        {
            Score = scoreDiff,
            Color = colorDiff,
            OtherStats = otherStatsDiff,
        };
    }

    private static Dictionary<string, string>? DiffOtherStats(Dictionary<string, string>? oldStat, Dictionary<string, string>? newStat)
    {
        if (newStat == null)
            return null;

        if (oldStat == null)
            return newStat;

        Dictionary<string, string> otherStatChange = newStat
            .Select(kvp =>
            {
                if (!oldStat.TryGetValue(kvp.Key, out string? oldStatValue))
                {
                    return (kvp.Key, kvp.Value);
                }
                if (kvp.Value != oldStatValue)
                {
                    return (kvp.Key, kvp.Value);
                }
                return (kvp.Key, (string?)null);
            })
            .Filter(statAndDiff => statAndDiff.Item2 != null)
            .Select(statAndDiff => (statAndDiff.Key, statAndDiff.Item2!))
            .ToDictionary();

        if (otherStatChange.Count == 0)
            return null;

        return otherStatChange;
    }
}
