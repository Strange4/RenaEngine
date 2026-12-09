// AI contribution: No substantial AI-generated code
import { fetchReplay } from "@/server/lib/replay-viewer";
import { getSession } from "@/server/lib/session";
import { isAdmin } from "@/shared/token";
import { NextRequest, NextResponse } from "next/server";

// The Game Server saves each finished test game as "{participantId}-test".
const REPLAY_ID_PATTERN = /^(\d+)-test$/;

// GET /api/viewer/replay/{replayId}
// 200 the recording: a JSON array of RenderableChange
// 401 not logged in
// 403 the replay belongs to another participant (admins can view any replay)
// 404 no replay with that ID
// 502 the Game Server could not be reached or failed
export async function GET(request: NextRequest, replayId: string) {
  const session = await getSession();
  if (!session) {
    return NextResponse.json({ error: "Not authenticated" }, { status: 401 });
  }

  // Rejecting other IDs here also keeps path tricks away from the Game Server, which turns the ID into a file name.
  const match = REPLAY_ID_PATTERN.exec(replayId);
  if (!match) {
    return NextResponse.json({ error: "Replay not found" }, { status: 404 });
  }

  if (!isAdmin(session) && match[1] !== session.participantId.toString()) {
    return NextResponse.json(
      { error: "You can only view your own replays unless you are an admin" },
      { status: 403 },
    );
  }

  const result = await fetchReplay(replayId, request.signal);

  if (result.status === "not-found") {
    return NextResponse.json({ error: "Replay not found" }, { status: 404 });
  }
  if (result.status === "unreachable") {
    return NextResponse.json(
      { error: "Could not reach the game server" },
      { status: 502 },
    );
  }

  return new Response(result.body, {
    headers: {
      "Content-Type": "application/json",
      // A participant's next test game overwrites their replay
      "Cache-Control": "no-store",
    },
  });
}
