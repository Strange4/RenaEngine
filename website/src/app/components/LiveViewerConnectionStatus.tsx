import type { ReactNode } from "react";
import { ConnectionState } from "@/shared/connectionStates";

// Usage requirements:
// - Pass the current ConnectionState; the caller must update it as connection status changes.
// - Provide the viewer content as children; it is rendered above the status indicator.
interface LiveViewerConnectionStatusProps {
  state: ConnectionState;
  children: ReactNode;
}

export default function LiveViewerConnectionStatus({
  state,
  children,
}: LiveViewerConnectionStatusProps) {
  return (
    <div className="live-viewer-frame">
      {children}
      <p
        className="live-viewer-connection-status"
        data-state={state.toLowerCase()}
        data-testid="connection-status"
        role="status"
        aria-live="polite"
      >
        {state}
      </p>
    </div>
  );
}
