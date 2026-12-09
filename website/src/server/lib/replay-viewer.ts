// AI contribution: No substantial AI-generated code
export type ReplayResult =
  | { status: "found"; body: ReadableStream<Uint8Array> }
  | { status: "not-found" }
  | { status: "unreachable" };

// Fetches a saved recording from the Game Server (GET /render/replay/{replayId}).
export async function fetchReplay(
  replayId: string,
  signal: AbortSignal,
): Promise<ReplayResult> {
  let baseUrl = process.env.GAME_SERVER_URL;
  if (!baseUrl) return { status: "unreachable" };
  baseUrl = baseUrl.endsWith("/") ? baseUrl : `${baseUrl}/`;

  const url = `${baseUrl}render/replay/${encodeURIComponent(replayId)}`;
  let response: Response;
  try {
    response = await fetch(url, {
      headers: { Accept: "application/json" },
      signal,
    });
  } catch {
    return { status: "unreachable" };
  }

  if (response.status === 404) return { status: "not-found" };
  if (!response.ok || !response.body) return { status: "unreachable" };
  return { status: "found", body: response.body };
}
