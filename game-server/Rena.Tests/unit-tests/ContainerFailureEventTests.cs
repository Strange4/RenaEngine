using Rena.Server.ContainerLogs;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class ContainerFailureEventTests
{
    private static readonly IDictionary<string, string> Labels = new Dictionary<string, string>
    {
        [DockerContainerEventListener.ParticipantIdLabel] = "42",
        [DockerContainerEventListener.RunIdLabel] = "run-123",
    };

    [Test]
    public void TryParseFailureEvent_RecordsNonzeroExitWithDockerTimestamp()
    {
        IDictionary<string, string> attributes = new Dictionary<string, string>(Labels) { ["exitCode"] = "1" };

        bool parsed = DockerContainerEventListener.TryParseFailureEvent(
            "container",
            "die",
            "container-123",
            attributes,
            1_767_000_000,
            out ContainerFailureEvent? failureEvent
        );

        Assert.That(parsed, Is.True);
        Assert.That(
            failureEvent,
            Is.EqualTo(
                new ContainerFailureEvent(
                    "container-123",
                    42,
                    "run-123",
                    "Container exited with code 1",
                    DateTimeOffset.FromUnixTimeSeconds(1_767_000_000)
                )
            )
        );
    }

    [Test]
    public void TryParseFailureEvent_IgnoresSuccessfulExit()
    {
        IDictionary<string, string> attributes = new Dictionary<string, string>(Labels) { ["exitCode"] = "0" };

        bool parsed = DockerContainerEventListener.TryParseFailureEvent(
            "container",
            "die",
            "container-123",
            attributes,
            1_767_000_000,
            out ContainerFailureEvent? failureEvent
        );

        Assert.That(parsed, Is.False);
        Assert.That(failureEvent, Is.Null);
    }

    [Test]
    public void TryParseFailureEvent_RecordsUnhealthyHealthcheck()
    {
        bool parsed = DockerContainerEventListener.TryParseFailureEvent(
            "container",
            "health_status: unhealthy",
            "container-123",
            Labels,
            0,
            out ContainerFailureEvent? failureEvent
        );

        Assert.That(parsed, Is.True);
        Assert.That(failureEvent?.FailureReason, Is.EqualTo("Container healthcheck reported unhealthy"));
        Assert.That(failureEvent?.FailedAt, Is.Null);
    }

    [Test]
    public void TryParseFailureEvent_IgnoresUnownedOrNonfailureEvents()
    {
        bool unowned = DockerContainerEventListener.TryParseFailureEvent(
            "container",
            "die",
            "container-123",
            new Dictionary<string, string> { ["exitCode"] = "1" },
            0,
            out _
        );
        bool healthy = DockerContainerEventListener.TryParseFailureEvent("container", "health_status: healthy", "container-123", Labels, 0, out _);

        Assert.That(unowned, Is.False);
        Assert.That(healthy, Is.False);
    }
}
