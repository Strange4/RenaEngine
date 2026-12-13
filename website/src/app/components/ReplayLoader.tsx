// AI contribution: No substantial AI-generated code
"use client";

import { useReplayRecording, type ReplayRecordingState } from "@/app/viewer/replayRecording";
import ReplayViewer, {type ReplayMessageState} from "./ReplayViewer";
import {useState} from "react";
import type {RenderableChange} from "@/shared/renderable";

interface ReplayLoaderProps {
  gameId: string; //replay ID from the /replay/{id} URL
}

export const LOADING_MESSAGE = "Loading replay...";
//Fallbacks in case the replay API route sends an error or if the request never reaches
export const NOT_FOUND_MESSAGE ="Replay not found";
export const LOAD_FAILED_MESSAGE = "This replay could not be loaded";

//Extra considered case: Recording is there but viewer can't draw it-- lacks map
export const UNREADABLE_MESSAGE = "This replay's recording could not be read";

//returns null when recording is loaded
export function getReplayMessage(replay: ReplayRecordingState): ReplayMessageState | null {
  switch(replay.state){
    case "loading":
      return {state: "loading", text: LOADING_MESSAGE};

    case "loaded":
      return null;
    case "failed":
      //using the route's message here, 404 gets its own state
      if (replay.httpStatus === 404){
        return {state: "not-found", text: replay.error ?? NOT_FOUND_MESSAGE};
      }
      //401, 403 "you can only view your own replays", and 502 "could not reach game server"
      return {state: "error", text: replay.error ?? LOAD_FAILED_MESSAGE};
  }
}

// Load the replay's recording and give it to the Replay Viewer (a message is shown where the game is supposed to be, when it gets loaded its drawn and the message disappears)
export default function ReplayLoader({ gameId }: ReplayLoaderProps) {
  const replay = useReplayRecording(gameId);
  const recording = replay.state === "loaded" ? replay.recording : undefined;

  //no-map recording case: we can't draw, show message through onLoadError
  //we remember which recording fails
  const [unreadableRecording, setUnreadableRecording] = useState<RenderableChange[] | null> (null);
  const viewerFailed = recording !== undefined && unreadableRecording === recording;

  const message: ReplayMessageState | null = viewerFailed ? {state: "error", text: UNREADABLE_MESSAGE} : getReplayMessage(replay);

  return(
    <ReplayViewer
    gameId={gameId}
    recording={recording}
    //message displayed in the middle of the pixijs canvas for the recording 
    message={message}
    onLoadError={()=> {
      //viewer fails if no recording yet (i.e. nothing to draw)--- this is expected and it won't crash, shows loading/erro message
      //ONLY a loaded recording that cannot get drawn is a true real error
      if(recording) setUnreadableRecording(recording);
    }}
    />
  );

}
