/* AI contribution: Below 50% AI-generated */
"use client";

import { useId, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";

/*
Research notes: how the replay viewer route works

- Page: /replay/{id} renders website/src/app/(pages)/replay/[id]/page.tsx. The "(pages)" folder is a route group and is not part of the URL.
- The {id} is a replay ID, not a game ID, even though the page heading shows it as "Game #{id}".
- Replay IDs look like "{participantId}-test" (e.g. "12-test"). The Game Server builds them in game-server/Rena/Server/GameSockets/GameRoomManager.cs:51.
- ReplayLoader passes the ID to useReplayRecording, which fetches /api/viewer/replay/{encodeURIComponent(id)} (website/src/app/viewer/replayRecording.ts:29).
- API route: website/src/app/api/viewer/replay/[replayId]/route.ts calls website/src/server/routes/viewer/replay.ts, which returns:
  - 401 if the user is not logged in
  - 404 if the ID does not match /^(\d+)-test$/ (so a malformed ID looks the same as a missing replay)
  - 403 unless the user is an admin or the ID's participant number is their own participantId
  - 404 or 502 for a missing replay or an unreachable Game Server, otherwise 200 with the recording (a RenderableChange[] JSON array)
- Game Server: GET /render/replay/{replayId} (game-server/Rena/Server/RenaServerSetup.cs:72) reads "{ReplayPath}/{replayId}.json". ReplayPath defaults to ./replays (game-server/Rena/RenaOptions.cs:48). The website reaches it through GAME_SERVER_URL (website/src/server/lib/replay-viewer.ts).
- A participant's next test game overwrites their replay, so an ID does not stay available as history.
- The e2e test website/tests/replay-viewer.spec.ts opens /replay/1-test with the API route mocked.
- The Replay button in PastGamesList.tsx is still disabled with a TODO, so this button is not wired there yet.
*/

interface ReplayViewerButtonProps {
  // Replay ID such as "12-test". When omitted, the component shows an input for the ID.
  replayId?: string;
}

export default function ReplayViewerButton({ replayId }: ReplayViewerButtonProps) {
  const router = useRouter();
  const inputId = useId();
  const [enteredId, setEnteredId] = useState("");
  const trimmedId = enteredId.trim();

  function openReplay(id: string) {
    router.push(`/replay/${encodeURIComponent(id)}`);
  }

  if (replayId !== undefined) {
    return (
      <button type="button" onClick={() => openReplay(replayId)}>
        Open replay
      </button>
    );
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (trimmedId) openReplay(trimmedId);
  }

  return (
    <form onSubmit={submit}>
      <label htmlFor={inputId}>Replay ID</label>
      <input
        id={inputId}
        type="text"
        value={enteredId}
        onChange={(event) => setEnteredId(event.target.value)}
      />
      <button type="submit" disabled={trimmedId === ""}>
        Open replay
      </button>
    </form>
  );
}
