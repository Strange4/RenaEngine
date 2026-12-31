// AI contribution: No substantial AI-generated code
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rena.GameEngine;
using Rena.Server.GameSockets;

namespace Rena.Server;

public class RenaServer<G, S, A>
    where G : IGame<S, A>, new()
    where S : class
    where A : class
{
    private readonly WebApplication _app;

    private RenaServer(WebApplication app)
    {
        _app = app;
    }

    public static async Task<RenaServer<G, S, A>> Create(string[] args)
    {
        if (File.Exists("../../.env"))
            DotNetEnv.Env.Load("../../.env");

        var builder = WebApplication.CreateBuilder(args);

        var options = builder.SetRenaServices<G, S, A>();

        RenaCLI.UseRenaCLI<G, S, A>(args, options);

        var app = builder.Build();

        if (!await BuildHouseBotImage(app, options))
        {
            Environment.Exit(1);
        }

        app.UseWebSockets();

        app.UseRenaEndpoints<G, S, A>();

        return new RenaServer<G, S, A>(app);
    }

    internal static async Task<bool> BuildHouseBotImage(WebApplication app, RenaOptions options)
    {
        bool success = false;
        using (var scope = app.Services.CreateScope())
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<IMatchMaker<G, S, A>>>();
            var matchMaker = scope.ServiceProvider.GetRequiredService<IMatchMaker<G, S, A>>();
            try
            {
                await matchMaker.BuildHostBotImage("host-bot-image-id", options.HouseBotZipPath, options.HouseBotDockerfile, "typescript");
                success = true;
            }
            catch (TimeoutException e)
            {
                logger.LogError(
                    "The request to build the house bot docker image has timed out. Please ensure that the docker service is properly running on the machine before trying again."
                );
                logger.LogDebug("{message}\n{stacktrace}", e.Message, e.StackTrace);
            }
            catch (Exception e)
            {
                logger.LogError("Failed to build house bot docker image\n{error message}", e.Message);
                logger.LogDebug("{}", e.StackTrace);
            }
        }
        return success;
    }

    public void Start()
    {
        _app.Run();
    }
}
