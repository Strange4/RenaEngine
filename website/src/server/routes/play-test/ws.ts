// AI contribution: 50% or more AI-generated
import { getBearerToken } from "@/server/lib/session";
import { isAdmin } from "@/shared/token";
import { NextResponse } from "next/server";

export const dynamic = "force-dynamic";

export function playTestWebSocketUrl(playerId: number): string | null {
  const baseUrl = process.env.GAME_SERVER_URL;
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
