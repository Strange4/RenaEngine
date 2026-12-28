// AI contribution: No substantial AI-generated code
namespace Rena.Server.Events;

internal class PlayerStatsDiffer
{
    public static PlayerStatsDiff? GetDiff(PlayerStatistics? oldStat, PlayerStatistics? newStat)
    {
        Dictionary<string, object> allOldStatistics = oldStat?.OtherStats?.ToDictionary(kvp => kvp.Key, kvp => (object)kvp.Value) ?? [];
        Dictionary<string, object> allNewStatistics = newStat?.OtherStats?.ToDictionary(kvp => kvp.Key, kvp => (object)kvp.Value) ?? [];

        if (oldStat?.Color != null)
            allOldStatistics["color"] = oldStat.Color;
        if (oldStat?.Score != null)
            allOldStatistics["score"] = oldStat.Score;

        if (newStat?.Color != null)
            allNewStatistics["color"] = newStat.Color;
        if (newStat?.Score != null)
            allNewStatistics["score"] = newStat.Score;

        (Dictionary<string, object> updated, HashSet<string> removed) = DiffStats(allOldStatistics, allNewStatistics);

        if (updated.Count == 0 && removed.Count == 0)
            return null;

        // csharpier-ignore
        return new()
        {
            Updated = updated.Count == 0 ? null : updated,
            Removed = removed.Count == 0 ? null : [.. removed.Order()]
        };
    }

    private static (Dictionary<string, object>, HashSet<string>) DiffStats(Dictionary<string, object> oldStat, Dictionary<string, object> newStat)
    {
        Dictionary<string, object> updated = new(newStat.Count);

        foreach (KeyValuePair<string, object> kvp in newStat)
        {
            if (!oldStat.TryGetValue(kvp.Key, out object? oldValue) || !Equals(kvp.Value, oldValue))
                updated.Add(kvp.Key, kvp.Value);
        }

        HashSet<string> removed = new(oldStat.Count);
        foreach (string key in oldStat.Keys)
        {
            if (!newStat.ContainsKey(key))
                removed.Add(key);
        }

        return (updated, removed);
    }
}
