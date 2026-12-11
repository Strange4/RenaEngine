// AI contribution: No substantial AI-generated code
import { type RenderableChange } from "@/shared/renderable";
import { ConnectionState } from "@/shared/connectionStates";

type RenderableChangeCallback = (changes: RenderableChange) => void;
type ConnectionStateCallback = (state: ConnectionState) => void;

export interface RenderableChangeSource {
  setChangeListener(callback: RenderableChangeCallback): void;
  getAllChanges(): RenderableChange[];
  close(): void;
}

export class SSERenderableChangeSource implements RenderableChangeSource {
  private changes: RenderableChange[] = [];
  private sse: EventSource;

  constructor(
    Url: string,
    private callback?: RenderableChangeCallback,
    private statusCallback?: ConnectionStateCallback,
  ) {
    this.statusCallback?.(ConnectionState.CONNECTING); // Viewer will show "Connecting" state to the user while it tries to connect to the server.
    this.sse = new EventSource(Url, {
      withCredentials: true
    });
    this.sse.addEventListener("change", (e) => this.onChange(e));

    // Connection has been established with the server.
    // Viewer will now show "Connected" state to the user.
    this.sse.addEventListener("open", () => {
      this.statusCallback?.(ConnectionState.CONNECTED);
    });

    // when the readyState is "CONNECTING", it is trying to reconnect.
    // when the readyState is "CLOSED", it has failed to reconnect and will not try again.
    this.sse.addEventListener("error", () => {
      if(this.sse.readyState === EventSource.CONNECTING) {
        this.statusCallback?.(ConnectionState.RECONNECTING);
      } else if(this.sse.readyState === EventSource.CLOSED) {
        this.statusCallback?.(ConnectionState.ERROR);
      }
    });


    // TODO: send game-ended event from the server when the game ends, so that the viewer can show 
    // "Ended" state to the user and stop trying to reconnect.
    this.sse.addEventListener("game-ended", () => {
      this.statusCallback?.(ConnectionState.ENDED);
      this.sse.close();
    });
  }

  setChangeListener(callback: RenderableChangeCallback): void {
    this.callback = callback;
  }

  getAllChanges(): RenderableChange[] {
    return this.changes;
  }

  close() {
    this.sse.close();
  }

  private onChange(e: MessageEvent<string>) {
    let change: RenderableChange;
    try {
      change = JSON.parse(e.data);
    } catch (error) {
      // skip bad messages instead of crashing the viewer
      console.error("Ignored a change from the Game Server that isn't valid JSON", error);
      return;
    }
    this.changes.push(change);
    this.callback?.call(undefined, change);
  }
}

export class RecordedRenderableChangeSource implements RenderableChangeSource {
  private changes: RenderableChange[];

  constructor(changes: RenderableChange[]) {
    this.changes = [...changes].sort((first, second) => first.index - second.index);
  }

  setChangeListener(_callback: RenderableChangeCallback): void { }

  getAllChanges(): RenderableChange[] {
    return this.changes;
  }

  close(): void { }
}
