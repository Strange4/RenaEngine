// AI contribution: No substantial AI-generated code
"use client";

import { useReplayRecording } from "@/app/viewer/replayRecording";
import ReplayViewer from "./ReplayViewer";

interface ReplayLoaderProps {
  gameId: string; //replay ID from the /replay/{id} URL
}

// Load the replay's recording and give it to the Replay Viewer (nothing is drawn until it loads)
export default function ReplayLoader({ gameId }: ReplayLoaderProps) {
  const replay = useReplayRecording(gameId);
  const recording = replay.state === "loaded" ? replay.recording : undefined;

  return <ReplayViewer gameId={gameId} recording={recording} />;
}
