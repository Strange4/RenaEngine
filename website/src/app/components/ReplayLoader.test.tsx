// AI contribution: No substantial AI-generated code
import { render } from "@testing-library/react";
import { useReplayRecording } from "@/app/viewer/replayRecording";
import { RenderableType, type RenderableChange } from "@/shared/renderable";
import ReplayLoader from "./ReplayLoader";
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

describe("ReplayLoader", () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it("loads the recording for the replay ID in the URL", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockUseReplayRecording).toHaveBeenCalledWith("42-test");
  });

  it("gives the loaded recording to the Replay Viewer", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loaded", recording: RECORDING });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual({ gameId: "42-test", recording: RECORDING });
  });

  it("gives the Replay Viewer no recording while loading", () => {
    mockUseReplayRecording.mockReturnValue({ state: "loading" });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual({ gameId: "42-test", recording: undefined });
  });

  it("gives the Replay Viewer no recording when loading failed", () => {
    mockUseReplayRecording.mockReturnValue({ state: "failed", httpStatus: 404 });

    render(<ReplayLoader gameId="42-test" />);

    expect(mockReplayViewer.mock.lastCall?.[0]).toEqual({ gameId: "42-test", recording: undefined });
  });
});
