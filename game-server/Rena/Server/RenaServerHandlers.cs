// AI contribution: Below 50% AI-generated
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rena.Generator;
using Rena.Server.ContainerLogs;
using Rena.Server.GameSockets;
using Rena.Server.Rendering;

namespace Rena.Server;

internal partial class RenaServerHandlers
{
    private static bool HasSubmissionEntrypoint(Stream stream)
    {
        using ZipArchive archive = new(stream, ZipArchiveMode.Read, leaveOpen: true);
        return archive.GetEntry("main.ts") is not null;
    }

    public static async Task<IResult> HandleDownloads(string languageName, IOptions<RenaOptions> options)
    {
        if (!ILanguageFactory.SupportedLanguageFactories.Any(factory => string.Equals(factory.LanguageName, languageName, StringComparison.Ordinal)))
        {
            return Results.NotFound($"{languageName} isn't supported as a language");
        }

        string zipName = Path.GetFullPath(Path.Combine(options.Value.GenerationDirectory, languageName + ".zip"));

        return !Path.Exists(zipName)
            ? Results.InternalServerError("Couldn't find the necessary zip file. Make sure that your game developper generated it")
            : Results.File(zipName, contentType: "application/zip");
    }

    public static async Task<IResult> HandleUpload(
        string playerId,
        IFormFile file,
        HttpRequest httpRequest,
        IOptions<RenaOptions> options,
        CompetitionSettingsState settings
    )
    {
        string authorization = httpRequest.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }
        string suppliedToken = authorization["Bearer ".Length..];
        if (!TokensMatch(suppliedToken, options.Value.AdminToken))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!PlayerIdRegex().IsMatch(playerId))
        {
            return Results.BadRequest("The player id is in a bad format");
        }
        if (file.Length > options.Value.MaxZipFileSizeBytes)
        {
            return Results.StatusCode(413);
        }

        List<string> allowedContentTypes = ["application/zip", "application/x-zip", "application/octet-stream", "application/x-zip-compressed"];

        if (!allowedContentTypes.Contains(file.ContentType) || !file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return Results.StatusCode(415);
        }

        try
        {
            await using Stream archiveStream = file.OpenReadStream();
            bool hasEntrypoint;
            if (archiveStream.CanSeek)
            {
                hasEntrypoint = HasSubmissionEntrypoint(archiveStream);
            }
            else
            {
                await using MemoryStream seekableStream = new((int)file.Length);
                await archiveStream.CopyToAsync(seekableStream);
                seekableStream.Position = 0;
                hasEntrypoint = HasSubmissionEntrypoint(seekableStream);
            }

            if (!hasEntrypoint)
            {
                return Results.UnprocessableEntity(
                    "Invalid ZIP structure.\nExpected:\nagent.zip\n└── main.ts\nmain.ts must be at the top level, not inside src/ or another folder."
                );
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
        {
            return Results.StatusCode(415);
        }

        // Recheck the setting where the submission is saved, after archive validation.
        if (!settings.TryGetFeature(RenaOptions.SubmissionsPausedFeatureKey, out bool paused))
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        if (paused)
        {
            return Results.Json(new { code = RenaOptions.SubmissionsPausedFeatureKey }, statusCode: StatusCodes.Status403Forbidden);
        }

        // Creates if not exist
        Directory.CreateDirectory(options.Value.UploadsDirectory);
        string fileName = Path.Combine(options.Value.UploadsDirectory, playerId + ".zip");
        using (FileStream fileStream = new(fileName, FileMode.Create, FileAccess.ReadWrite))
        {
            await file.CopyToAsync(fileStream);
        }
        // TODO (147) : build a docker image in the background

        return Results.Accepted();
    }

    public static async Task HandleSSEConnection(
        string playerId,
        HttpContext context,
        IGameRoomManager manager,
        ILogger<RenaServerHandlers> logger,
        IHostApplicationLifetime hostAppLifetime,
        CancellationToken requestCancelationToken
    )
    {
        using CancellationTokenSource tokenSource = CancellationTokenSource.CreateLinkedTokenSource(
            requestCancelationToken,
            hostAppLifetime.ApplicationStopping
        );
        CancellationToken ct = tokenSource.Token;
        RenderableBroadcaster broadcaster = manager.GetBroadcasterForPlayer(playerId);

        context.Response.Headers.ContentType = "text/event-stream";
        Channel<RenderableChange> channel = broadcaster.Connect();
        try
        {
            await context.Response.Body.FlushAsync(ct);
            await foreach (RenderableChange change in channel.Reader.ReadAllAsync(ct))
            {
                string json = System.Text.Json.JsonSerializer.Serialize(change);
                await context.Response.WriteAsync($"event: change\ndata: {json}\n\n", cancellationToken: ct);
                await context.Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("SSE connection for: {playerId} was cancelled", playerId);
        }
        finally
        {
            broadcaster.Disconnect(channel);
        }
    }

    public static async Task<IResult> HandleGetReplay(string replayId, IReplayManager replayManager, CancellationToken ct)
    {
        string? replayPath = replayManager.GetReplayPath(replayId);
        if (replayPath is null)
        {
            return Results.NotFound($"Replay '{replayId}' not found");
        }
        return Results.File(replayPath, contentType: "application/json");
    }

    public static async Task<IResult> HandleGetContainerLogs(
        int participantId,
        int? page,
        int? pageSize,
        HttpRequest request,
        IOptions<RenaOptions> options,
        IContainerFailureLogStore logStore,
        CancellationToken cancellationToken
    )
    {
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        string authorization = request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        string suppliedToken = authorization["Bearer ".Length..];
        if (!TokensMatch(suppliedToken, options.Value.AdminToken))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        int requestedPage = page ?? 1;
        int requestedPageSize = pageSize ?? 3;
        if (participantId < 1 || requestedPage < 1 || requestedPageSize is < 1 or > 50)
        {
            return Results.BadRequest("participantId, page, and pageSize must be positive; pageSize cannot exceed 50");
        }

        ContainerFailureLogPage result = await logStore.GetPageAsync(participantId, requestedPage, requestedPageSize, cancellationToken);
        return Results.Ok(result);
    }

    public static IResult GetFeatureSetting(string featureKey, CompetitionSettingsState settings)
    {
        return settings.TryGetFeature(featureKey, out bool enabled) ? Results.Ok(new FeatureSettingResponse(enabled)) : Results.NotFound();
    }

    public static IResult UpdateFeatureSetting(
        string featureKey,
        UpdateFeatureSettingRequest request,
        HttpRequest httpRequest,
        CompetitionSettingsState settings,
        IOptions<RenaOptions> options
    )
    {
        string authorization = httpRequest.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization))
        {
            return Results.Unauthorized();
        }

        const string bearerPrefix = "Bearer ";
        if (!authorization.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        string suppliedToken = authorization[bearerPrefix.Length..];
        if (!TokensMatch(suppliedToken, options.Value.AdminToken))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (request.Enabled is not bool enabled)
        {
            return Results.BadRequest("enabled must be a boolean");
        }

        return settings.TrySetFeature(featureKey, enabled) ? Results.Ok(new FeatureSettingResponse(enabled)) : Results.NotFound();
    }

    private static bool TokensMatch(string suppliedToken, string expectedToken)
    {
        byte[] suppliedBytes = Encoding.UTF8.GetBytes(suppliedToken);
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expectedToken);
        return suppliedBytes.Length == expectedBytes.Length && CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
    }

    [GeneratedRegex(@"^PLAYER-\d+$")]
    private static partial Regex PlayerIdRegex();
}
