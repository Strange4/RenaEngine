using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rena.Server;
using Rena.Server.ContainerLogs;

namespace Rena.Tests.Integration;

[TestFixture]
public class ContainerLogsEndpointTests
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private string _logsDirectory = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        this._logsDirectory = Path.Combine(Path.GetTempPath(), $"container-log-endpoint-{Guid.NewGuid():N}");
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [] });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RenaOptions:TSProtoPath"] = "TESTING",
                ["RenaOptions:AdminToken"] = "TEST-ADMIN-TOKEN",
                ["RenaOptions:ContainerLogsDirectory"] = this._logsDirectory,
            }
        );
        builder.SetRenaServices<TestGame, GameState, GameAction>();
        this._app = builder.Build();
        this._app.UseRenaEndpoints<TestGame, GameState, GameAction>();
        await this._app.StartAsync();
        this._client = this._app.GetTestClient();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        this._client?.Dispose();
        if (this._app is not null)
        {
            await this._app.DisposeAsync();
        }
        if (Directory.Exists(this._logsDirectory))
        {
            Directory.Delete(this._logsDirectory, recursive: true);
        }
    }

    [Test]
    public async Task GetContainerLogs_RequiresServiceAuthorization()
    {
        using HttpResponseMessage response = await this._client.GetAsync("/internal/container-logs/42");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GetContainerLogs_RejectsInvalidServiceToken()
    {
        using HttpRequestMessage request = CreateRequest("/internal/container-logs/42", "INVALID");

        using HttpResponseMessage response = await this._client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task GetContainerLogs_ReturnsNewestThreeForParticipantByDefault()
    {
        IContainerFailureLogStore store = this._app.Services.GetRequiredService<IContainerFailureLogStore>();
        await store.SaveAsync(CreateLog("older", 42, DateTimeOffset.Parse("2026-01-01T00:00:00Z")));
        await store.SaveAsync(CreateLog("newer", 42, DateTimeOffset.Parse("2026-01-03T00:00:00Z")));
        await store.SaveAsync(CreateLog("middle", 42, DateTimeOffset.Parse("2026-01-02T00:00:00Z")));
        await store.SaveAsync(CreateLog("oldest", 42, DateTimeOffset.Parse("2025-12-31T00:00:00Z")));
        await store.SaveAsync(CreateLog("other-user", 7, DateTimeOffset.Parse("2026-01-04T00:00:00Z")));
        using HttpRequestMessage request = CreateRequest("/internal/container-logs/42");

        using HttpResponseMessage response = await this._client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        ContainerFailureLogPage? page = await response.Content.ReadFromJsonAsync<ContainerFailureLogPage>();
        Assert.That(page?.PageSize, Is.EqualTo(3));
        Assert.That(page?.TotalCount, Is.EqualTo(4));
        Assert.That(page?.Logs.Select(log => log.ContainerId), Is.EqualTo(new[] { "newer", "middle", "older" }));
    }

    [Test]
    public async Task GetContainerLogs_RejectsInvalidPagination()
    {
        using HttpRequestMessage request = CreateRequest("/internal/container-logs/42?page=0&pageSize=51");

        using HttpResponseMessage response = await this._client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private static HttpRequestMessage CreateRequest(string url, string token = "TEST-ADMIN-TOKEN")
    {
        HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    private static ContainerFailureLog CreateLog(string containerId, int participantId, DateTimeOffset failedAt) =>
        new(containerId, containerId, participantId, failedAt, "exit code 1", "stdout", "stderr", false);
}
