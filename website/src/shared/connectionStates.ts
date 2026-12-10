// AI contribution: No substantial AI-generated code

// This file defines the possible connection states for the connection
// between the viewer and the game server when receiving real-time updates.
// It is used to manage the connection state in the viewer and provide feedback to the user.
export enum ConnectionState {
  CONNECTING = "Connecting",
  CONNECTED = "Connected",
  RECONNECTING = "Reconnecting",
  ENDED = "Ended",
  ERROR = "Error",
}
