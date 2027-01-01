// AI contribution: No substantial AI-generated code
using Rena.Server.Events;

namespace Rena.Tests.Unit;

[TestFixture]
public class PlayerStatsDifferTest
{
    [Test]
    public void TestStatsDiffer_NewChangesGetSetInDiff()
    {
        PlayerStatistics? noStats = null;
        PlayerStatistics newStats = new()
        {
            Score = 1,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(noStats, newStats);
        PlayerStatsDiff wantedDiff = new()
        {
            Updated = new()
            {
                { "score", 1 },
                { "color", "blue" },
                { "number_of_boats", "1" },
            },
        };
        Assert.That(diff, Is.Not.Null);
        Assert.That(diff, Is.EqualTo(wantedDiff));
    }

    [Test]
    public void TestStatsDiffer_SameStatsNotSetInDiff()
    {
        PlayerStatistics firstStats = new()
        {
            Score = 1,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatistics sameStats = firstStats;
        PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(firstStats, sameStats);

        Assert.That(diff, Is.Null);
    }

    [Test]
    public void TestStatsDiffer_PartialSameStatsNotSetInDiff()
    {
        PlayerStatistics firstStats = new()
        {
            Score = 1,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatistics newStats = new()
        {
            Score = 2,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(firstStats, newStats);
        PlayerStatsDiff wantedDiff = new() { Updated = new() { { "score", 2 } } };

        Assert.That(diff, Is.Not.Null);
        Assert.That(diff, Is.EqualTo(wantedDiff));
    }

    [Test]
    public void TestStatsDiffer_UnsetStatsRemovedInDiff()
    {
        PlayerStatistics firstStats = new()
        {
            Score = 1,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatistics newStats = new();
        PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(firstStats, newStats);
        PlayerStatsDiff wantedDiff = new() { Removed = ["color", "number_of_boats", "score"] };

        Assert.That(diff, Is.Not.Null);
        Assert.That(diff, Is.EqualTo(wantedDiff));
    }

    [Test]
    public void TestStatsDiffer_NullNewStatsRemovedInDiff()
    {
        PlayerStatistics firstStats = new()
        {
            Score = 1,
            Color = "blue",
            OtherStats = new() { { "number_of_boats", "1" } },
        };
        PlayerStatsDiff? diff = PlayerStatsDiffer.GetDiff(firstStats, null);
        PlayerStatsDiff wantedDiff = new() { Removed = ["color", "number_of_boats", "score"] };

        Assert.That(diff, Is.Not.Null);
        Assert.That(diff, Is.EqualTo(wantedDiff));
    }
}
