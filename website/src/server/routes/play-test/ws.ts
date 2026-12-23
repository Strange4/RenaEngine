// AI contribution: Below 50% AI-generated
import { getBearerToken } from "@/server/lib/session";
import { isRegisteredParticipant } from "@/server/lib/user-store";
import { isAdmin } from "@/shared/token";
import { NextResponse } from "next/server";

export const dynamic = "force-dynamic";

export function playTestWebSocketUrl(playerId: number): string | null {
  const baseUrl = process.env.WEBSOCKET_URL || process.env.GAME_SERVER_URL;
  if (!baseUrl) return null;

  try {
    const base = baseUrl.endsWith("/") ? baseUrl : `${baseUrl}/`;
    const url = new URL(`game/connect/test/${playerId}`, base);
    url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
    return url.toString();
  } catch {
    return null;
  }
}

export async function GET() {
  const session = await getBearerToken();

  if (!session) {
    return NextResponse.json({ error: "Not authenticated" }, { status: 401 });
  }

  if (isAdmin(session)) {
    return NextResponse.json(
      { error: "Only participants can play test games" },
      { status: 403 },
    );
  }

  // The session cookie only proves its format, so confirm the token is registered.
  let registered: boolean;
  try {
    registered = isRegisteredParticipant(session.participantId, session.token);
  } catch (error) {
    console.error("Could not verify the participant token", error);
    return NextResponse.json(
      { error: "Could not verify your session" },
      { status: 503 },
    );
  }

  if (!registered) {
    return NextResponse.json({ error: "Not authenticated" }, { status: 401 });
  }

  // TODO #275: Use actual websockets instead of just sending the url
  const url = playTestWebSocketUrl(session.participantId);
  if (!url) {
    return NextResponse.json(
      { error: "Could not reach the game server" },
      { status: 502 },
    );
  }

  return NextResponse.json({ url });
}
