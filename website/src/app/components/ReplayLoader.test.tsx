// AI contribution: No substantial AI-generated code
import { render, act } from "@testing-library/react";
import { useReplayRecording } from "@/app/viewer/replayRecording";
import { RenderableType, type RenderableChange } from "@/shared/renderable";
import ReplayLoader, {getReplayMessage, LOAD_FAILED_MESSAGE, LOADING_MESSAGE, NOT_FOUND_MESSAGE, UNREADABLE_MESSAGE} from "./ReplayLoader";
import ReplayViewer from "./ReplayViewer";

jest.mock("./ReplayViewer", () => ({
  __esModule: true,
  default: jest.fn(() => null),
}));

jest.mock("@/app/viewer/replayRecording", () => ({
  useReplayRecording: jest.fn(),
}));

const mockUseReplayRecording = jest.mocked(useReplayRecording);
const mockReplayViewer = jest.mocked(ReplayViewer);

const RECORDING: RenderableChange[] = [
  {
    index: 0,
    changes: [{ id: "map", position: [0, 0], assetPath: "/sprites/map.png", size: [10, 5], type: RenderableType.MAP, layer: 0 }]
  }
];
//the props last given by ReplayLoader to ReplayViewer
const viewerProps= ()=> mockReplayViewer.mock.lastCall![0];
//viewer couldn't draw the given recording
const failViewer= () => act(() => viewerProps().onLoadError?.());

describe("ReplayLoader", () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  //Some tests need changing in order to pass, AI helped with the tests
  
  it("loads the recording for the replay ID in the URL", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockUseReplayRecording).toHaveBeenCalledWith("42-test");
  });
  
//2.9.3 adds in message and onLoadError, so they need to be included as well for it to pass
  it("gives the loaded recording to the Replay Viewer", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: RECORDING });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual(expect.objectContaining({ gameId: "42-test", recording: RECORDING }));
  });

  it("gives the Replay Viewer no recording while loading", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual(expect.objectContaining({ gameId: "42-test", recording: undefined }));
  });

  it("gives the Replay Viewer no recording when loading failed", () => {
    mockUseReplayRecording.mockReturnValue({ state: "failed", httpStatus: 404 });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual(expect.objectContaining({ gameId: "42-test", recording: undefined }));
  });

//2.9.3
it("gives the Replay Viewer a loading message while loading", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });

    render(<ReplayLoader gameId="42-test" />);

    expect(viewerProps().message).toEqual({ state: "loading", text: LOADING_MESSAGE });
  });

  it("gives the Replay Viewer the route's message when loading failed", () => {
    mockUseReplayRecording.mockReturnValue({ state: "failed", httpStatus: 404, error: "Replay not found" });

    render(<ReplayLoader gameId="42-test" />);

    expect(viewerProps().message).toEqual({ state: "not-found", text: "Replay not found" });
  });

  it("gives the Replay Viewer no message once the recording has loaded", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: RECORDING });

    render(<ReplayLoader gameId="42-test" />);

    expect(viewerProps().message).toBeNull();
  });

  it("shows an error message when the viewer cannot draw the loaded recording", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: RECORDING });
    render(<ReplayLoader gameId="42-test" />);

    failViewer();

    expect(viewerProps().message).toEqual({ state: "error", text: UNREADABLE_MESSAGE });
  });

  it("ignores the viewer failing while there is no recording yet", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });
    render(<ReplayLoader gameId="42-test" />);

    // the viewer can't draw an empty recording, that's expected while loading
    failViewer();

    expect(viewerProps().message).toEqual({ state: "loading", text: LOADING_MESSAGE });
  });

  it("clears the viewer error when another recording loads", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: RECORDING });
    const { rerender } = render(<ReplayLoader gameId="42-test" />);
    failViewer();

    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: [...RECORDING] });
    rerender(<ReplayLoader gameId="7-test" />);

    expect(viewerProps().message).toBeNull();
  });
});

describe("getReplayMessage", () => {
  it("shows a loading message while the recording is being fetched", () => {
    expect(getReplayMessage({ state: "loading" })).toEqual({ state: "loading", text: LOADING_MESSAGE });
  });

  it("shows nothing once the recording has loaded", () => {
    expect(getReplayMessage({ state: "loaded", recording: RECORDING })).toBeNull();
  });

  it("shows the route's not-found message when the replay does not exist", () => {
    expect(getReplayMessage({ state: "failed", httpStatus: 404, error: "Replay not found" }))
      .toEqual({ state: "not-found", text: "Replay not found" });
  });

  it("shows a not-found message when a 404 has no message", () => {
    expect(getReplayMessage({ state: "failed", httpStatus: 404 }))
      .toEqual({ state: "not-found", text: NOT_FOUND_MESSAGE });
  });

  // the error responses of the replay API route (2.9.1)
  it.each([
    [401, "Not authenticated"],
    [403, "You can only view your own replays unless you are an admin"],
    [502, "Could not reach the game server"],
  ])("shows the route's error message for status %p", (httpStatus, error) => {
    expect(getReplayMessage({ state: "failed", httpStatus, error })).toEqual({ state: "error", text: error });
  });

  // e.g. a 500 without a JSON body, or no internet (httpStatus null)
  it.each([500, null])("shows a general error message when status %p has no message", (httpStatus) => {
    expect(getReplayMessage({ state: "failed", httpStatus })).toEqual({ state: "error", text: LOAD_FAILED_MESSAGE });
  });

});
