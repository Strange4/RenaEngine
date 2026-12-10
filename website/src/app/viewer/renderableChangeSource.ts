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
    this.statusCallback?.(ConnectionState.CONNECTING);
    this.sse = new EventSource(Url, {
      withCredentials: true
    });
    this.sse.addEventListener("change", (e) => this.onChange(e));

    this.sse.addEventListener("open", () => {
      this.statusCallback?.(ConnectionState.CONNECTED);
    });

    this.sse.addEventListener("error", () => {
      if(this.sse.readyState === EventSource.CONNECTING) {
        this.statusCallback?.(ConnectionState.RECONNECTING);
      } else if(this.sse.readyState === EventSource.CLOSED) {
        this.statusCallback?.(ConnectionState.ERROR);
      }
    });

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
