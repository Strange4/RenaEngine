// AI contribution: No substantial AI-generated code
using System.Net.WebSockets;
using Microsoft.AspNetCore.Http;

namespace Rena.Server.GameSockets;

using Microsoft.Extensions.Logging;
using Rena.GameEngine;

internal class GameSocketHandler<G, S, A>(IGameRoomManager gameRoomManager, ILogger<GameSocketHandler<G, S, A>> logger)
    where G : IGame<S, A>
    where S : class
    where A : class
{
    public async Task GameConnect(HttpContext context, string playerId, CancellationToken cancelToken = default)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            logger.LogInformation("{ConnectionId}: Not a websocket request, rejecting", context.Connection.Id);
            context.Response.StatusCode = 400;
            return;
        }

        if (string.IsNullOrWhiteSpace(playerId))
        {
            logger.LogInformation("{ConnectionId}: Missing required PlayerId, rejecting", context.Connection.Id);
            context.Response.StatusCode = 400;
            return;
        }

        WebSocket webSocket = await context.WebSockets.AcceptWebSocketAsync();

        GameSocketConnection<G, S, A> gameConnection = new(webSocket, playerId, gameRoomManager, logger);

        var closeStatus = WebSocketCloseStatus.NormalClosure;
        var closeMessage = "Closing normally";
        try
        {
            await gameConnection.HandleConnection(cancelToken);
        }
        catch (OperationCanceledException e)
        {
            logger.LogError(
                "[OperationCancelledException]: Server cancelled game connection {ConnectionId} | {error message} | {stacktrace}",
                context.Connection.Id,
                e.Message,
                e.StackTrace
            );
            closeStatus = WebSocketCloseStatus.EndpointUnavailable;
            closeMessage = "Connection has been cancelled by the server";
        }
        catch (Exception e)
        {
            logger.LogError(
                "[UnnexpectedConnectionError]: Something went wrong with {ConnectionId} | {error message} | {stacktrace}",
                context.Connection.Id,
                e.Message,
                e.StackTrace
            );
            closeStatus = WebSocketCloseStatus.InternalServerError;
            closeMessage = "Something unnexpected happened";
        }
        finally
        {
            if (webSocket.State == WebSocketState.Open)
            {
                try
                {
                    await webSocket.CloseOutputAsync(closeStatus, closeMessage, cancelToken);
                }
                catch (OperationCanceledException cancelled)
                {
                    logger.LogError(
                        "[OperationCancelledException]: Disconnecting {ConnectionId} was cancelled by the server | {error message} | {stacktrace}",
                        context.Connection.Id,
                        cancelled.Message,
                        cancelled.StackTrace
                    );
                }
            }
            webSocket.Dispose();
        }
    }
}
