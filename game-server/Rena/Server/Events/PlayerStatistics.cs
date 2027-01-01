// AI contribution: No substantial AI-generated code
using System.Text.Json.Serialization;

namespace Rena.Server.Events;

public class PlayerStatistics
{
    public int? Score;
    public string? Color;
    public Dictionary<string, string>? OtherStats;
}

internal readonly struct PlayerStatsDiff
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, object>? Updated { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Removed { get; init; }

    public override bool Equals(object? other)
    {
        if (other == null || other is not PlayerStatsDiff otherDiff)
            return false;

        return DictionariesEquals(this.Updated, otherDiff.Updated) && ListsEquals(this.Removed, otherDiff.Removed);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(this.Updated, this.Removed);
    }

    // Source - https://stackoverflow.com/a/3804455
    // Posted by LukeH, modified by community. See post 'Timeline' for change history
    // Retrieved 2026-12-22, License - CC BY-SA 3.0
    private static bool DictionariesEquals<TKey, TValue>(Dictionary<TKey, TValue>? dict1, Dictionary<TKey, TValue>? dict2)
        where TKey : notnull
    {
        if (dict1 == dict2)
            return true;
        if ((dict1 == null) || (dict2 == null))
            return false;
        if (dict1.Count != dict2.Count)
            return false;

        var valueComparer = EqualityComparer<TValue>.Default;

        foreach (var kvp in dict1)
        {
            if (!dict2.TryGetValue(kvp.Key, out TValue? value2))
                return false;
            if (!valueComparer.Equals(kvp.Value, value2))
                return false;
        }
        return true;
    }

    private static bool ListsEquals<TKey>(List<TKey>? list1, List<TKey>? list2)
    {
        if (list1 == list2)
            return true;
        if ((list1 == null) || (list2 == null))
            return false;

        return list1.SequenceEqual(list2);
    }
}

internal readonly struct PlayerStatsChangeEvent
{
    public PlayerStatsChangeEvent() { }

    public string EventType { get; } = "PLAYER_STATS_CHANGE";
    public required Dictionary<string, PlayerStatsDiff> PlayerStatistics { get; init; }
}
