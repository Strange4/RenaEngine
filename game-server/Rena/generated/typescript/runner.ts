// AI contribution: No substantial AI-generated code
import Play, { URL as playerGivenURL, PLAYER_TOKEN, TURN_DELAY } from "../main.ts";
import { State, Action } from "./gameTypes.ts";

const delay = Number(process.env.TURN_DELAY) || TURN_DELAY;

async function sleep(ms: number): Promise<void> {
  if (ms <= 0) {
    return Promise.resolve();
  }
  return new Promise(
    (resolve) => setTimeout(resolve, ms)
  );
}

async function websocketURL(): Promise<URL> {
  if (process.env.URL) {
    return new URL(process.env.URL);
  }
  const url = playerGivenURL.endsWith("/") ? playerGivenURL : `${playerGivenURL}/`
  const response = await fetch(new globalThis.URL("api/play-test/ws", url), {
    headers: { Authorization: `Bearer ${PLAYER_TOKEN}` },
  });
  if (!response.ok) {
    throw new Error(`Could not get game server URL (${response.status})`);
  }

  const result: unknown = await response.json();
  if (
    typeof result !== "object" ||
    result === null
  ) {
    throw new Error("The website returned an invalid game server URL");
  }
  const resultURL = (result as ({ url: string })).url;

  if (typeof resultURL !== "string") {
    throw new Error("The website returned an invalid game server URL");
  }
  return new URL(resultURL);
}

async function connectToTestGame(): Promise<void> {
  const websiteUrl = await websocketURL();

  const ws = new WebSocket(websiteUrl);
  ws.binaryType = "arraybuffer";

  ws.onopen = () => {
    console.log("Connected to server");
  };

  ws.onmessage = async (event: MessageEvent<ArrayBuffer>) => {
    try {
      const state = State.decode(new Uint8Array(event.data));
      console.log("Received: event", state);
      await sleep(delay);
      const action = await Play(state);
      console.log("Sending", action);
      ws.send(Action.encode(action).finish());
    } catch (error) {
      console.error("Could not process game state:", error);
      ws.close();
    }
  };

  ws.onerror = (error) => {
    console.error("WebSocket error:", error);
  };

  ws.onclose = (event) => {
    console.log(`Disconnected (Code: ${event.code}, Reason: ${event.reason})`);
  };
}

void connectToTestGame().catch((error: unknown) => {
  console.error("Could not connect to test game:", error);
  process.exitCode = 1;
});
