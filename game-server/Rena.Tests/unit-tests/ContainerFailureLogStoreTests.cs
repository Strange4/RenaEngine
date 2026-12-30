using Rena.Server.ContainerLogs;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class ContainerFailureLogStoreTests
{
    [Test]
    public async Task GetPageAsync_ReturnsNewestLogsForOnlyTheRequestedParticipant()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"container-logs-{Guid.NewGuid():N}");
        JsonContainerFailureLogStore store = new(directory);
        try
        {
            await store.SaveAsync(CreateLog("container-1", participantId: 7, DateTimeOffset.Parse("2026-01-01T00:00:00Z")));
            await store.SaveAsync(CreateLog("container-2", participantId: 7, DateTimeOffset.Parse("2026-01-03T00:00:00Z")));
            await store.SaveAsync(CreateLog("container-3", participantId: 7, DateTimeOffset.Parse("2026-01-02T00:00:00Z")));
            await store.SaveAsync(CreateLog("container-4", participantId: 8, DateTimeOffset.Parse("2026-01-04T00:00:00Z")));

            ContainerFailureLogPage firstPage = await store.GetPageAsync(7, page: 1, pageSize: 2);
            ContainerFailureLogPage secondPage = await store.GetPageAsync(7, page: 2, pageSize: 2);

            Assert.That(firstPage.Logs.Select(log => log.ContainerId), Is.EqualTo(new[] { "container-2", "container-3" }));
            Assert.That(firstPage.TotalCount, Is.EqualTo(3));
            Assert.That(firstPage.TotalPages, Is.EqualTo(2));
            Assert.That(secondPage.Logs.Select(log => log.ContainerId), Is.EqualTo(new[] { "container-1" }));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Test]
    public async Task SaveAsync_UpdatesSnapshotWhenAContainerEmitsAnotherFailureEvent()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"container-logs-{Guid.NewGuid():N}");
        JsonContainerFailureLogStore store = new(directory);
        ContainerFailureLog log = CreateLog("container-1", 7, DateTimeOffset.UtcNow);
        try
        {
            await store.SaveAsync(log);
            await store.SaveAsync(log with { FailureReason = "duplicate event" });

            ContainerFailureLogPage page = await store.GetPageAsync(7, page: 1, pageSize: 3);

            Assert.That(page.TotalCount, Is.EqualTo(1));
            Assert.That(page.Logs[0].FailureReason, Is.EqualTo("duplicate event"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Test]
    public async Task ContainsAsync_IsScopedToParticipantAndContainer()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"container-logs-{Guid.NewGuid():N}");
        JsonContainerFailureLogStore store = new(directory);
        try
        {
            await store.SaveAsync(CreateLog("container-1", 7, DateTimeOffset.UtcNow));

            Assert.That(await store.ContainsAsync(7, "container-1"), Is.True);
            Assert.That(await store.ContainsAsync(8, "container-1"), Is.False);
            Assert.That(await store.ContainsAsync(7, "container-2"), Is.False);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static ContainerFailureLog CreateLog(string containerId, int participantId, DateTimeOffset failedAt) =>
        new(containerId, containerId, participantId, failedAt, "exit code 1", "stdout", "stderr", false);
}
