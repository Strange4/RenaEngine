// AI contribution: Below 50% AI-generated
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Rena.Server;
using Rena.Server.DockerManager;

namespace Rena.Tests.Integration;

[TestFixture]
public class EndpointTests
{
    private WebApplication _app;
    private HttpClient _client;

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
    public async Task DefaultEndpointTest()
    {
        var response = await _client.GetAsync("/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var content = await response.Content.ReadAsStringAsync();
        Assert.That(content, Is.EqualTo("Hello World!"));
    }

    [Test]
    public void DockerService_ResolvesWithAvailableLanguageStrategies()
    {
        IDockerService dockerService = _app.Services.GetRequiredService<IDockerService>();

        Assert.That(dockerService, Is.TypeOf<DockerService>());
    }

    [Test]
    public async Task TestFeatureSetting_AdminCanEnableAndDisableIt()
    {
        using HttpResponseMessage initialResponse = await _client.GetAsync("/settings/features/test-feature");
        Assert.That(initialResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        TestFeatureSettingDto? initialSetting = await initialResponse.Content.ReadFromJsonAsync<TestFeatureSettingDto>();
        Assert.That(initialSetting?.Enabled, Is.False);

        using HttpResponseMessage unknownFeatureResponse = await _client.GetAsync("/settings/features/unknown");
        Assert.That(unknownFeatureResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        using HttpResponseMessage missingTokenResponse = await _client.PutAsJsonAsync("/settings/features/test-feature", new { enabled = true });
        Assert.That(missingTokenResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        using HttpRequestMessage wrongTokenRequest = CreateSettingRequest(true, "WRONG-TOKEN");
        using HttpResponseMessage wrongTokenResponse = await _client.SendAsync(wrongTokenRequest);
        Assert.That(wrongTokenResponse.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));

        using HttpRequestMessage invalidBodyRequest = new(HttpMethod.Put, "/settings/features/test-feature")
        {
            Content = JsonContent.Create(new { enabled = "yes" }),
        };
        invalidBodyRequest.Headers.Authorization = new("Bearer", "TEST-ADMIN-TOKEN");
        using HttpResponseMessage invalidBodyResponse = await _client.SendAsync(invalidBodyRequest);
        Assert.That(invalidBodyResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using HttpRequestMessage missingEnabledRequest = new(HttpMethod.Put, "/settings/features/test-feature")
        {
            Content = JsonContent.Create(new Dictionary<string, bool>()),
        };
        missingEnabledRequest.Headers.Authorization = new("Bearer", "TEST-ADMIN-TOKEN");
        using HttpResponseMessage missingEnabledResponse = await _client.SendAsync(missingEnabledRequest);
        Assert.That(missingEnabledResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using HttpResponseMessage unchangedResponse = await _client.GetAsync("/settings/features/test-feature");
        TestFeatureSettingDto? unchangedSetting = await unchangedResponse.Content.ReadFromJsonAsync<TestFeatureSettingDto>();
        Assert.That(unchangedSetting?.Enabled, Is.False);

        using HttpRequestMessage enableRequest = CreateSettingRequest(true, "TEST-ADMIN-TOKEN");
        using HttpResponseMessage enableResponse = await _client.SendAsync(enableRequest);
        Assert.That(enableResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        TestFeatureSettingDto? enabledSetting = await enableResponse.Content.ReadFromJsonAsync<TestFeatureSettingDto>();
        Assert.That(enabledSetting?.Enabled, Is.True);

        using HttpResponseMessage currentResponse = await _client.GetAsync("/settings/features/test-feature");
        TestFeatureSettingDto? currentSetting = await currentResponse.Content.ReadFromJsonAsync<TestFeatureSettingDto>();
        Assert.That(currentSetting?.Enabled, Is.True);

        using HttpRequestMessage disableRequest = CreateSettingRequest(false, "TEST-ADMIN-TOKEN");
        using HttpResponseMessage disableResponse = await _client.SendAsync(disableRequest);
        Assert.That(disableResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        TestFeatureSettingDto? disabledSetting = await disableResponse.Content.ReadFromJsonAsync<TestFeatureSettingDto>();
        Assert.That(disabledSetting?.Enabled, Is.False);
    }

    private static HttpRequestMessage CreateSettingRequest(bool enabled, string token)
    {
        HttpRequestMessage request = new(HttpMethod.Put, "/settings/features/test-feature") { Content = JsonContent.Create(new { enabled }) };
        request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    [Test]
    public async Task GetReplay_ReturnsNotFound_WhenReplayDoesNotExist()
    {
        using HttpResponseMessage response = await _client.GetAsync("/render/replay/non-existent-replay");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetReplay_ReturnsOk_WhenReplayExists()
    {
        string replayFolder = "./replays";
        string testId = "testId";
        string filePath = Path.Combine(replayFolder, $"{testId}.json");
        Directory.CreateDirectory(replayFolder);
        await File.WriteAllTextAsync(filePath, "[]");
        try
        {
            using HttpResponseMessage response = await _client.GetAsync($"/render/replay/{testId}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}

[TestFixture]
public class UploadEndpointTests
{
    private WebApplication _app;
    private HttpClient _client;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [] });

        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                { "RenaOptions:TSProtoPath", "TESTING" },
                { "RenaOptions:UploadsDirectory", "./uploads" },
                { "RenaOptions:AdminToken", "TEST-ADMIN-TOKEN" },
            }
        );
        builder.SetRenaServices<TestGame, GameState, GameAction>();

        _app = builder.Build();

        _app.UseRenaEndpoints<TestGame, GameState, GameAction>();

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

    [TearDown]
    public async Task Cleanup()
    {
        if (Directory.Exists("./uploads"))
            Directory.Delete("./uploads", true);
    }

    [Test]
    public async Task Uploads_WritesFile()
    {
        // Prepare zip
        using MultipartFormDataContent formData = new();
        using MemoryStream zipStream = new();
        using (ZipArchive zipArchive = new(zipStream, ZipArchiveMode.Create, true))
        {
            ZipArchiveEntry entry = zipArchive.CreateEntry("main.ts", CompressionLevel.NoCompression);

            using StreamWriter writer = new(entry.Open());
            writer.Write("function main() { console.log(\"Hello world!\"); }; main();");
        }
        ByteArrayContent content = new(zipStream.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        formData.Add(content, "file", "TestFile.zip");
        string playerId = "PLAYER-42";

        // Send zip
        using HttpRequestMessage request = CreateUploadRequest(playerId, formData);
        HttpResponseMessage response = await _client.SendAsync(request);

        // Verify Zip
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        string zipFilePath = Path.Combine("./uploads", $"{playerId}.zip");
        Assert.That(zipFilePath, Does.Exist);

        using ZipArchive localZip = await ZipFile.OpenReadAsync(zipFilePath);

        Assert.That(localZip.Entries.Length, Is.EqualTo(1));
        ZipArchiveEntry? zipFile = localZip.GetEntry("main.ts");
        Assert.That(zipFile, Is.Not.Null);
    }

    [Test]
    public async Task Uploads_PauseBlocksNewSubmissionsAndResumeAllowsThem()
    {
        using HttpResponseMessage initialSetting = await _client.GetAsync("/settings/features/submissions-paused");
        Assert.That(initialSetting.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await initialSetting.Content.ReadFromJsonAsync<TestFeatureSettingDto>())?.Enabled, Is.False);

        try
        {
            await this.SetSubmissionsPaused(true);
            using HttpRequestMessage blocked = CreateUploadRequest("PLAYER-42", CreateZipForm("main.ts"));
            using HttpResponseMessage rejected = await _client.SendAsync(blocked);
            Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await rejected.Content.ReadFromJsonAsync<UploadErrorDto>())?.Code, Is.EqualTo("submissions-paused"));
            Assert.That(Path.Combine("./uploads", "PLAYER-42.zip"), Does.Not.Exist);
        }
        finally
        {
            await this.SetSubmissionsPaused(false);
        }

        using HttpRequestMessage resumed = CreateUploadRequest("PLAYER-42", CreateZipForm("main.ts"));
        using HttpResponseMessage accepted = await _client.SendAsync(resumed);
        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        Assert.That(Path.Combine("./uploads", "PLAYER-42.zip"), Does.Exist);
    }

    [Test]
    public async Task Uploads_RefusesNonZip()
    {
        // Prepare file
        using MultipartFormDataContent formData = new();
        ByteArrayContent content = new(Encoding.UTF8.GetBytes("I am a file"));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        formData.Add(content, "file", "file.txt");
        string playerId = "PLAYER-42";

        // Send file
        using HttpRequestMessage request = CreateUploadRequest(playerId, formData);
        HttpResponseMessage response = await _client.SendAsync(request);

        // Verify that is wasn't accepted
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType));
    }

    [Test]
    public async Task Uploads_RefusesBadPlayerID()
    {
        // Prepare file
        using MultipartFormDataContent formData = new();
        ByteArrayContent content = new(Encoding.UTF8.GetBytes("I am a file"));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        formData.Add(content, "file", "file.zip");
        string playerId = "passwd.exe";

        // Send file
        using HttpRequestMessage request = CreateUploadRequest(playerId, formData);
        HttpResponseMessage response = await _client.SendAsync(request);

        // Verify that is wasn't accepted
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Uploads_RequiresServiceAuthorization()
    {
        using MultipartFormDataContent formData = CreateZipForm("main.ts");
        using HttpRequestMessage request = CreateUploadRequest("PLAYER-42", formData, null);

        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Uploads_RejectsInvalidServiceAuthorization()
    {
        using MultipartFormDataContent formData = CreateZipForm("main.ts");
        using HttpRequestMessage request = CreateUploadRequest("PLAYER-42", formData, "INVALID-SERVICE-TOKEN");

        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Uploads_BuffersNonSeekableArchiveStream()
    {
        byte[] contents = CreateZipBytes("main.ts");
        IFormFile file = new NonSeekableFormFile(contents);
        DefaultHttpContext context = new();
        context.Request.Headers.Authorization = "Bearer TEST-ADMIN-TOKEN";
        IOptions<RenaOptions> options = Options.Create(
            new RenaOptions
            {
                TSProtoPath = "TESTING",
                AdminToken = "TEST-ADMIN-TOKEN",
                UploadsDirectory = "./uploads",
            }
        );

        IResult result = await RenaServerHandlers.HandleUpload("PLAYER-42", file, context.Request, options, new CompetitionSettingsState(options));

        Assert.That(result, Is.InstanceOf<IStatusCodeHttpResult>());
        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(StatusCodes.Status202Accepted));
    }

    [Test]
    public async Task Uploads_RefusesArchiveWithoutEntrypoint()
    {
        using MultipartFormDataContent formData = CreateZipForm("src/main.ts");
        using HttpRequestMessage request = CreateUploadRequest("PLAYER-42", formData);

        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity));
    }

    [Test]
    public async Task Uploads_RefusesMalformedZip()
    {
        using MultipartFormDataContent formData = new();
        ByteArrayContent content = new(Encoding.UTF8.GetBytes("not a zip"));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        formData.Add(content, "file", "file.zip");
        using HttpRequestMessage request = CreateUploadRequest("PLAYER-42", formData);

        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType));
    }

    private static HttpRequestMessage CreateUploadRequest(string playerId, MultipartFormDataContent content, string? token = "TEST-ADMIN-TOKEN")
    {
        HttpRequestMessage request = new(HttpMethod.Post, $"/upload/{playerId}") { Content = content };
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    private async Task SetSubmissionsPaused(bool enabled)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, "/settings/features/submissions-paused")
        {
            Content = JsonContent.Create(new { enabled }),
        };
        request.Headers.Authorization = new("Bearer", "TEST-ADMIN-TOKEN");
        using HttpResponseMessage response = await _client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    private static MultipartFormDataContent CreateZipForm(string entryName)
    {
        MultipartFormDataContent formData = [];
        ByteArrayContent content = new(CreateZipBytes(entryName));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        formData.Add(content, "file", "TestFile.zip");
        return formData;
    }

    private static byte[] CreateZipBytes(string entryName)
    {
        using MemoryStream zipStream = new();
        using (ZipArchive zipArchive = new(zipStream, ZipArchiveMode.Create, true))
        {
            zipArchive.CreateEntry(entryName, CompressionLevel.NoCompression);
        }
        return zipStream.ToArray();
    }

    private sealed class NonSeekableFormFile(byte[] contents) : IFormFile
    {
        public string ContentType => "application/zip";
        public string ContentDisposition => string.Empty;
        public IHeaderDictionary Headers { get; } = new HeaderDictionary();
        public long Length => contents.Length;
        public string Name => "file";
        public string FileName => "TestFile.zip";

        public void CopyTo(Stream target)
        {
            target.Write(contents);
        }

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        {
            return target.WriteAsync(contents, cancellationToken).AsTask();
        }

        public Stream OpenReadStream()
        {
            return new NonSeekableReadStream(contents);
        }
    }

    private sealed class NonSeekableReadStream(byte[] contents) : MemoryStream(contents, writable: false)
    {
        public override bool CanSeek => false;

        public override long Seek(long offset, SeekOrigin loc)
        {
            throw new NotSupportedException();
        }
    }

    private sealed record UploadErrorDto(string Code);
}

public record TestFeatureSettingDto(bool Enabled);
