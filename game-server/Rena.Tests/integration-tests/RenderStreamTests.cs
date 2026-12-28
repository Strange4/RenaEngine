// AI contribution: 50% or more AI-generated
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rena.Server;
using Rena.Server.Events;
using Rena.Server.GameSockets;

namespace Rena.Tests.Integration;

[TestFixture]
public class RenderStreamTests
{
    private WebApplication _app;
    private HttpClient _client;
    private IGameRoomManager _gameRoomManager;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [] });

        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                { "RenaOptions:TSProtoPath", "TESTING" },
                { "RenaOptions:AdminToken", "TEST-ADMIN-TOKEN" },
                { "RenaOptions:Features:test-feature", "false" },
            }
        );

        builder.SetRenaServices<TestGame, GameState, GameAction>();

        _app = builder.Build();

        _app.UseRenaEndpoints<TestGame, GameState, GameAction>();
        _gameRoomManager = _app.Services.GetRequiredService<IGameRoomManager>();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task RenderStreamEndpoint_WatchesStreamThatHasNotStarted()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        using HttpRequestMessage request = new(HttpMethod.Get, "/render/stream/pid1");
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        List<UpdateMessage> renderables = this._gameRoomManager.GetBroadcasterForPlayer("pid1").GetHistory();
        Assert.That(renderables, Is.Empty);
    }

    [Test]
    public async Task RenderStreamEndpoint_StreamsRenderableEventsOnly()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        using HttpRequestMessage request = new(HttpMethod.Get, "/render/stream/pid2");
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));

        this._gameRoomManager.GetBroadcasterForPlayer("pid2")
            .SetGameState(
                [
                    new GameRenderable
                    {
                        Id = "sse-test",
                        Position = [1, 1],
                        AssetPath = "/sprites/test.png",
                        Size = [1, 1],
                        Type = RenderableType.MAP,
                        Layer = 0,
                    },
                ],
                []
            );

        // StreamReader has ReadLineAsync useful for SSE
        using StreamReader streamReader = new(await response.Content.ReadAsStreamAsync(cts.Token));

        string expectedJson = """
        {
            "index": 0,
            "events": [
            {
                "eventType": "RENDERABLE_CHANGE",
                "changes": [
                    {
                        "id": "sse-test",
                        "position": [1, 1],
                        "assetPath": "/sprites/test.png",
                        "size": [1, 1],
                        "type": "MAP",
                        "layer": 0
                    }
                ]
            }
            ]
        }
""";
        await ReadAndExpectJsonEvent(streamReader, expectedJson, cts.Token);

        cts.Cancel();
    }

    [Test]
    public async Task RenderStreamEndpoint_StreamsEmptyEventsWhenNoEvents()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        using HttpRequestMessage request = new(HttpMethod.Get, "/render/stream/pid3");
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));

        this._gameRoomManager.GetBroadcasterForPlayer("pid3").SetGameState([], []);

        using StreamReader streamReader = new(await response.Content.ReadAsStreamAsync(cts.Token));

        string expectedJson = """
        {
            "index": 0,
            "events": []
        }
""";

        await ReadAndExpectJsonEvent(streamReader, expectedJson, cts.Token);

        cts.Cancel();
    }

    [Test]
    public async Task RenderStreamEndpoint_StreamsSSEEvents()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        using HttpRequestMessage request = new(HttpMethod.Get, "/render/stream/pid4");
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));

        this._gameRoomManager.GetBroadcasterForPlayer("pid4")
            .SetGameState(
                [
                    new GameRenderable
                    {
                        Id = "sse-test",
                        Position = [1, 1],
                        AssetPath = "/sprites/test.png",
                        Size = [1, 1],
                        Type = RenderableType.MAP,
                        Layer = 0,
                    },
                ],
                new()
                {
                    {
                        "pid4",
                        new() { Score = 1, Color = "blue" }
                    },
                }
            );

        // StreamReader has ReadLineAsync useful for SSE
        using StreamReader streamReader = new(await response.Content.ReadAsStreamAsync(cts.Token));

        string expectedJson = """
        {
            "index": 0,
            "events": [
            {
                "eventType": "RENDERABLE_CHANGE",
                "changes": [
                    {
                        "id": "sse-test",
                        "position": [1, 1],
                        "assetPath": "/sprites/test.png",
                        "size": [1, 1],
                        "type": "MAP",
                        "layer": 0
                    }
                ]
            },
            {
                "eventType": "PLAYER_STATS_CHANGE",
                "playerStatistics":
                {
                    "pid4":
                    {
                        "updated": { "score": 1, "color": "blue"}
                    }
                }
            }
            ]
        }
""";
        await ReadAndExpectJsonEvent(streamReader, expectedJson, cts.Token);

        cts.Cancel();
    }

    [Test]
    public async Task RenderStreamEndpoint_SendsRemovedStatistics()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken.None);

        using HttpRequestMessage request = new(HttpMethod.Get, "/render/stream/pid5");
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/event-stream"));

        this._gameRoomManager.GetBroadcasterForPlayer("pid5")
            .SetGameState(
                [],
                new()
                {
                    {
                        "pid5",
                        new() { Score = 1, Color = "blue" }
                    },
                }
            );
        this._gameRoomManager.GetBroadcasterForPlayer("pid5").SetGameState([], []);

        // StreamReader has ReadLineAsync useful for SSE
        using StreamReader streamReader = new(await response.Content.ReadAsStreamAsync(cts.Token));

        string expectedFirstUpdate = """
        {
            "index": 0,
            "events": [
            {
                "eventType": "PLAYER_STATS_CHANGE",
                "playerStatistics":
                {
                    "pid5":
                    {
                        "updated": { "score": 1, "color": "blue"}
                    }
                }
            }
            ]
        }
""";
        await ReadAndExpectJsonEvent(streamReader, expectedFirstUpdate, cts.Token);

        string expectedSecondUpdate = """
        {
            "index": 1,
            "events": [
            {
                "eventType": "PLAYER_STATS_CHANGE",
                "playerStatistics":
                {
                    "pid5":
                    {
                        "removed": ["color", "score"]
                    }
                }
            }
            ]
        }
""";

        await ReadAndExpectJsonEvent(streamReader, expectedSecondUpdate, cts.Token);

        cts.Cancel();
    }

    private static async Task ReadAndExpectJsonEvent(StreamReader reader, string json, CancellationToken token)
    {
        string? eventLine = await reader.ReadLineAsync(token);
        if (eventLine == "")
            eventLine = await reader.ReadLineAsync(token);
        string? dataLine = await reader.ReadLineAsync(token);

        Assert.That(eventLine, Is.EqualTo("event: change"));
        Assert.That(dataLine, Does.StartWith("data: "));

        JsonDocument expectedData = JsonDocument.Parse(json);
        JsonDocument actualData = JsonDocument.Parse(dataLine["data: ".Length..]);
        Assert.That(
            JsonElement.DeepEquals(expectedData.RootElement, actualData.RootElement),
            $"{expectedData.RootElement} \n\n {actualData.RootElement}"
        );
    }
}
