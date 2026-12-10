// AI contribution: No substantial AI-generated code
import { useEffect, useState } from "react";
import type { RenderableChange } from "@/shared/renderable";

// Where the recording of the replay being viewed is at.
// httpStatus is the replay API route's status code or null
export type ReplayRecordingState =
  | { state: "loading" }
  | { state: "loaded"; recording: RenderableChange[] }
  | { state: "failed"; httpStatus: number | null };

// Get the saved recording of a finished game from the replay API route
export async function fetchReplayRecording(replayId: string, signal: AbortSignal): Promise<ReplayRecordingState> {
  try {
    const response = await fetch(`/api/viewer/replay/${encodeURIComponent(replayId)}`, { signal });
    if (!response.ok) {
      return { state: "failed", httpStatus: response.status };
    }

    const recording = await response.json();
    if (!Array.isArray(recording)) {
      return { state: "failed", httpStatus: null };
    }
    return { state: "loaded", recording };
  } catch {
    // request failed or response wasn't JSON
    return { state: "failed", httpStatus: null };
  }
}

// Load the recording of given replay and load it again when replay ID changes
export function useReplayRecording(replayId: string): ReplayRecordingState {
  const [recording, setRecording] = useState<ReplayRecordingState>({ state: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    setRecording({ state: "loading" });

    //void: fetchReplayRecording never rejects, it returns "failed" instead
    void fetchReplayRecording(replayId, controller.signal).then((result) => {
      // ID changed or viewer closed while loading
      if (!controller.signal.aborted) {
        setRecording(result);
      }
    });

    return () => controller.abort();
  }, [replayId]);

  return recording;
}
