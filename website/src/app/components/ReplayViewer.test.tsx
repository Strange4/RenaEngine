// AI contribution: 50% or more AI-generated
import { act, render, screen, waitFor, fireEvent} from "@testing-library/react";
import { AssetLoader } from "@/app/viewer/assetLoader";
import { getSceneSource } from "@/app/viewer/sceneSource";
import { RecordedRenderableChangeSource } from "@/app/viewer/renderableChangeSource";
import { RenderableType, type GameRenderable, type RenderableChange, type ViewerSetup } from "@/shared/renderable";
import ReplayViewer from "./ReplayViewer";
import {ReplayController} from "@/app/viewer/replayController"

const TEST_SETUP: ViewerSetup = { tileSize: 40, resolution: [400, 200] };

const ship: GameRenderable = {
  id: "ship",
  position: [1, 1],
  assetPath: "/sprites/ship1.png",
  size: [2, 1],
  rotation: 0,
  type: RenderableType.OBJECT,
  layer: 1,
};

const map: GameRenderable = {
  id: "map",
  position: [0, 0],
  assetPath: "/sprites/map.png",
  size: [10, 5],
  type: RenderableType.MAP,
  layer: 0,
};

// the first change of a recording is the initial scene
const FIRST: RenderableChange = { index: 0, changes: [map, ship] };

jest.mock("pixi.js", () => {
  const appInstances: any[] = [];
  const spriteInstances: any[] = [];

  const MockContainer = jest.fn().mockImplementation(() => ({ label: "", sortableChildren: false, addChild: jest.fn() }));

  const MockApplication = jest.fn().mockImplementation(() => {
    const app = {
      canvas: document.createElement("canvas"),
      init: jest.fn().mockResolvedValue(undefined),
      destroy: jest.fn(),
      renderer: { resize: jest.fn() },
      stage: new MockContainer(),
      ticker: {add: jest.fn()},
    };
    appInstances.push(app);
    return app;
  });

  const MockSprite = jest.fn().mockImplementation((texture) => {
    const sprite = { texture, position: { set: jest.fn() }, anchor: { set: jest.fn() }, destroy: jest.fn() };
    spriteInstances.push(sprite);
    return sprite;
  });

  return {
    Application: MockApplication,
    Container: MockContainer,
    Sprite: MockSprite,
    __appInstances: appInstances,
    __spriteInstances: spriteInstances,
  };
});

jest.mock("@/app/viewer/assetLoader", () => ({
  AssetLoader: jest.fn().mockImplementation(() => ({
    loadFor: jest.fn().mockResolvedValue(undefined),
    getTexture: jest.fn().mockReturnValue("mock-texture"),
  })),
}));

const mockGetInitialScene = jest.fn();

jest.mock("@/app/viewer/sceneSource", () => ({
  getSceneSource: jest.fn(() => ({ getInitialScene: mockGetInitialScene })),
}));

//Adding extra coverage: uses the controller
jest.mock("@/app/viewer/replayController", ()=> {
  const actual = jest.requireActual("@/app/viewer/replayController");
  return{
    ...actual,
    ReplayController: jest.fn((...args: unknown[]) => new actual.ReplayController(...args)),
  };
});

const getPixiMocks = () =>
  jest.requireMock("pixi.js") as {
    __appInstances: Array<{ canvas: HTMLCanvasElement; init: jest.Mock; destroy: jest.Mock; renderer: { resize: jest.Mock }; stage: unknown }>;
    __spriteInstances: unknown[];
  };

describe("ReplayViewer", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    delete (globalThis as { ResizeObserver?: unknown }).ResizeObserver;
    getPixiMocks().__appInstances.length = 0;
    getPixiMocks().__spriteInstances.length = 0;
    mockGetInitialScene.mockResolvedValue({ setup: TEST_SETUP, renderables: [map, ship] });
  });

  it("puts the controls under the canvas", () => {
    mockGetInitialScene.mockReturnValue(new Promise(() => undefined));
    render(<ReplayViewer gameId="1" />);

    const viewer = screen.getByTestId("replay-viewer");
    const controls = screen.getByRole("toolbar", { name: "Replay controls" });

    expect(viewer.lastElementChild).toBe(controls);
    expect(viewer.firstElementChild).toBe(screen.getByTestId("replay-canvas"));
  });

  it("draws the initial scene", async () => {
    render(<ReplayViewer gameId="42" />);

    const canvas = screen.getByTestId("replay-canvas");
    const app = getPixiMocks().__appInstances[0];
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));

    expect(getSceneSource).toHaveBeenCalledWith(expect.any(RecordedRenderableChangeSource));
    expect(canvas).toHaveStyle({ height: "200px" });
    expect(canvas).toContainElement(app.canvas);
    expect(app.init).toHaveBeenCalledWith({ width: 400, height: 200, background: "#1f2937", antialias: true });
  });

  it("resizes the canvas when the container width changes", async () => {
    let resize!: (entries: Array<{ contentRect: { width: number } }>) => void;
    (globalThis as { ResizeObserver?: unknown }).ResizeObserver = class {
      observe = jest.fn();
      disconnect = jest.fn();

      constructor(callback: typeof resize) {
        resize = callback;
      }
    };

    render(<ReplayViewer gameId="1" />);
    const app = getPixiMocks().__appInstances[0] as {
      renderer: { resize: jest.Mock };
    };
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));

    act(() => {
      resize([{ contentRect: { width: 200 } }]);
    });

    expect(app.renderer.resize).toHaveBeenCalledWith(200, 100);
    expect(screen.getByTestId("replay-canvas")).toHaveStyle({ height: "100px" });
  });

  it("destroys the app on unmount", async () => {
    const { unmount } = render(<ReplayViewer gameId="1" />);
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));

    unmount();

    expect(getPixiMocks().__appInstances[0].destroy).toHaveBeenCalledWith(true, { children: true });
  });

  it("does not init pixi if unmounted while loading the scene", async () => {
    let resolveScene!: (scene: unknown) => void;
    mockGetInitialScene.mockReturnValue(new Promise((resolve) => (resolveScene = resolve)));

    const { unmount } = render(<ReplayViewer gameId="1" />);
    const app = getPixiMocks().__appInstances[0];
    unmount();
    await act(async () => resolveScene({ setup: TEST_SETUP, renderables: [map, ship] }));

    expect(app.init).not.toHaveBeenCalled();
    expect(app.destroy).not.toHaveBeenCalled();
  });

  it("destroys the app if unmounted during init", async () => {
    let resolveInit!: () => void;
    const { unmount } = render(<ReplayViewer gameId="1" />);
    const app = getPixiMocks().__appInstances[0];
    app.init.mockReturnValue(new Promise<void>((resolve) => (resolveInit = resolve)));

    await waitFor(() => expect(app.init).toHaveBeenCalled());
    unmount();
    await act(async () => resolveInit());

    expect(app.destroy).toHaveBeenCalledWith(true, { children: true });
    expect(getPixiMocks().__spriteInstances).toHaveLength(0);
  });

  it("does not draw sprites if unmounted while loading assets", async () => {
    let resolveAssets: (() => void) | undefined;
    (AssetLoader as jest.Mock).mockImplementationOnce(() => ({
      loadFor: jest.fn(() => new Promise<void>((resolve) => (resolveAssets = resolve))),
      getTexture: jest.fn().mockReturnValue("mock-texture"),
    }));

    const { unmount } = render(<ReplayViewer gameId="1" />);
    await waitFor(() => expect(resolveAssets).toBeDefined());
    unmount();
    await act(async () => resolveAssets?.());

    expect(getPixiMocks().__spriteInstances).toHaveLength(0);
  });

  it("logs an error if loading fails", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    try {
      const failure = new Error("no scene");
      mockGetInitialScene.mockRejectedValueOnce(failure);

      render(<ReplayViewer gameId="1" />);

      await waitFor(() => expect(errorSpy).toHaveBeenCalledWith("Failed to load the replay", failure));
      expect(getPixiMocks().__appInstances[0].init).not.toHaveBeenCalled();
    } finally {
      errorSpy.mockRestore();
    }
  });

  //Extra coverage-- checking if it displays the selected speed
  it("shows the selected new speed in the controls bar", async() =>{

    render(<ReplayViewer gameId="1" />);
    //wait for viewer to create controller then fire events
    await waitFor(() => expect(ReplayController).toHaveBeenCalledTimes(1));
    fireEvent.click(screen.getByRole("button", {name: "Speed 1x"}));
    fireEvent.click(screen.getByRole("menuitemradio", {name: "2x"}));

    //switched the speed from 1x to 2x, we should see this displayed on the button now
    expect(await screen.findByRole("button", {name: "Speed 2x"})).toBeInTheDocument();
  });

  it("connects the play and pause controls to the controller", async () => {
    render(
      <ReplayViewer
        gameId="1"
        recording={[FIRST, { index: 1, changes: [map] }]}
      />,
    );

    await waitFor(() => expect(ReplayController).toHaveBeenCalledTimes(1));

    fireEvent.click(screen.getByRole("button", { name: "Play" }));
    expect(await screen.findByRole("button", { name: "Pause" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Pause" }));
    expect(await screen.findByRole("button", { name: "Play" })).toBeInTheDocument();
  });

  it("steps forward one change at a time and disables the button at the end", async () => {
    const flag: GameRenderable = { ...ship, id: "flag", type: RenderableType.DECORATION };
    render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [flag] }]} />);
    const stepForward = screen.getByRole("button", { name: "Step forward" });

    await waitFor(() => expect(stepForward).toBeEnabled());
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));
    fireEvent.click(stepForward);

    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(3));
    await waitFor(() => expect(stepForward).toBeDisabled());
    expect(screen.getByRole("button", { name: "Play" })).toBeInTheDocument();
  });

  it("disables step forward when the recording is empty", async () => {
    render(<ReplayViewer gameId="1" />);

    await waitFor(() => expect(ReplayController).toHaveBeenCalledTimes(1));

    expect(screen.getByRole("button", { name: "Step forward" })).toBeDisabled();
  });

  it("logs an error if stepping forward fails", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    const actual = jest.requireActual("@/app/viewer/replayController") as typeof import("@/app/viewer/replayController");
    const failure = new Error("step failed");
    const stepSpy = jest.spyOn(actual.ReplayController.prototype, "stepForward").mockRejectedValueOnce(failure);
    try {
      render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [map] }]} />);
      const stepForward = screen.getByRole("button", { name: "Step forward" });
      await waitFor(() => expect(stepForward).toBeEnabled());

      fireEvent.click(stepForward);

      await waitFor(() => expect(errorSpy).toHaveBeenCalledWith("Failed to step forward", failure));
    } finally {
      stepSpy.mockRestore();
      errorSpy.mockRestore();
    }
  });

  it("steps back to the previous change and disables the button at the start", async () => {
    const flag: GameRenderable = { ...ship, id: "flag", type: RenderableType.DECORATION };
    render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [flag] }]} />);
    const stepForward = screen.getByRole("button", { name: "Step forward" });
    const stepBack = screen.getByRole("button", { name: "Step back" });

    await waitFor(() => expect(stepForward).toBeEnabled());
    expect(stepBack).toBeDisabled();
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));

    fireEvent.click(stepForward);
    await waitFor(() => expect(stepBack).toBeEnabled());
    const flagSprite = getPixiMocks().__spriteInstances[2] as { destroy: jest.Mock };

    fireEvent.click(stepBack);
    await waitFor(() => expect(stepBack).toBeDisabled());
    expect(flagSprite.destroy).toHaveBeenCalled();
    expect(stepForward).toBeEnabled();
  });

  it("logs an error if stepping backward fails", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    const actual = jest.requireActual("@/app/viewer/replayController") as typeof import("@/app/viewer/replayController");
    const failure = new Error("step failed");
    const stepSpy = jest.spyOn(actual.ReplayController.prototype, "stepBackward").mockRejectedValueOnce(failure);
    try {
      render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [map] }]} />);
      const stepForward = screen.getByRole("button", { name: "Step forward" });
      const stepBack = screen.getByRole("button", { name: "Step back" });
      await waitFor(() => expect(stepForward).toBeEnabled());
      fireEvent.click(stepForward);
      await waitFor(() => expect(stepBack).toBeEnabled());

      fireEvent.click(stepBack);

      await waitFor(() => expect(errorSpy).toHaveBeenCalledWith("Failed to step backward", failure));
    } finally {
      stepSpy.mockRestore();
      errorSpy.mockRestore();
    }
  });

  it("plays back the recording after the first change", async () => {
    const flag: GameRenderable = { ...ship, id: "flag", type: RenderableType.DECORATION };
    render(<ReplayViewer gameId="1" recording={[{ index: 1, changes: [flag] }, FIRST]} />);

    await waitFor(() => expect(ReplayController).toHaveBeenCalledTimes(1));

    expect(ReplayController).toHaveBeenCalledWith(expect.any(Object), [{ index: 1, changes: [flag] }], [map, ship]);
  });

  it("goes to the end and back to the start, disabling the buttons at each boundary", async () => {
    const flag: GameRenderable = { ...ship, id: "flag", type: RenderableType.DECORATION };
    const boat: GameRenderable = { ...ship, id: "boat" };
    render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [flag] }, { index: 2, changes: [boat] }]} />);
    const goToStart = screen.getByRole("button", { name: "Go to start" });
    const goToEnd = screen.getByRole("button", { name: "Go to end" });

    await waitFor(() => expect(goToEnd).toBeEnabled());
    expect(goToStart).toBeDisabled();
    await waitFor(() => expect(getPixiMocks().__spriteInstances).toHaveLength(2));

    fireEvent.click(goToEnd);
    await waitFor(() => expect(goToEnd).toBeDisabled());
    expect(getPixiMocks().__spriteInstances).toHaveLength(4);
    expect(goToStart).toBeEnabled();
    expect(screen.getByRole("button", { name: "Play" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Step forward" })).toBeDisabled();

    const [flagSprite, boatSprite] = getPixiMocks().__spriteInstances.slice(2) as Array<{ destroy: jest.Mock }>;
    fireEvent.click(goToStart);
    await waitFor(() => expect(goToStart).toBeDisabled());
    expect(flagSprite.destroy).toHaveBeenCalled();
    expect(boatSprite.destroy).toHaveBeenCalled();
    expect(goToEnd).toBeEnabled();
    expect(screen.getByRole("button", { name: "Play" })).toBeEnabled();
    expect(screen.getByRole("button", { name: "Step back" })).toBeDisabled();
  });

  it("disables every playback button when the recording is empty", async () => {
    render(<ReplayViewer gameId="1" />);

    await waitFor(() => expect(ReplayController).toHaveBeenCalledTimes(1));

    for (const name of ["Step back", "Go to start", "Play", "Go to end", "Step forward"]) {
      expect(screen.getByRole("button", { name })).toBeDisabled();
    }
  });

  it("disables play before the replay has loaded", () => {
    mockGetInitialScene.mockReturnValue(new Promise(() => undefined));
    render(<ReplayViewer gameId="1" recording={[{ index: 1, changes: [map] }]} />);

    expect(screen.getByRole("button", { name: "Play" })).toBeDisabled();
  });

  it.each([
    ["Go to end", "goToEnd", "Failed to go to end"],
    ["Go to start", "goToStart", "Failed to go to start"],
  ] as const)("logs an error if %s fails", async (name, method, message) => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    const actual = jest.requireActual("@/app/viewer/replayController") as typeof import("@/app/viewer/replayController");
    const failure = new Error("jump failed");
    const jumpSpy = jest.spyOn(actual.ReplayController.prototype, method).mockRejectedValueOnce(failure);
    try {
      render(<ReplayViewer gameId="1" recording={[FIRST, { index: 1, changes: [map] }]} />);
      const stepForward = screen.getByRole("button", { name: "Step forward" });
      await waitFor(() => expect(stepForward).toBeEnabled());
      if (method === "goToStart") {
        fireEvent.click(stepForward);
        await waitFor(() => expect(screen.getByRole("button", { name })).toBeEnabled());
      }

      fireEvent.click(screen.getByRole("button", { name }));

      await waitFor(() => expect(errorSpy).toHaveBeenCalledWith(message, failure));
    } finally {
      jumpSpy.mockRestore();
      errorSpy.mockRestore();
    }
  });
  //AI helped with the writing of the tests
  it("shows the message in the middle of the canvas area", () => {
    mockGetInitialScene.mockReturnValue(new Promise(() => undefined));

    render(<ReplayViewer gameId="1" message={{ state: "loading", text: "Loading replay..." }} />);

    const message = screen.getByRole("status");
    expect(message).toHaveTextContent("Loading replay...");
    expect(message).toHaveAttribute("data-state", "loading");
    expect(screen.getByTestId("replay-canvas")).toContainElement(message);
  });

  it("announces error messages as alerts", () => {
    mockGetInitialScene.mockReturnValue(new Promise(() => undefined));

    render(<ReplayViewer gameId="1" message={{ state: "not-found", text: "Replay not found" }} />);

    expect(screen.getByRole("alert")).toHaveTextContent("Replay not found");
  });

  it("shows no message when there is none", () => {
    render(<ReplayViewer gameId="1" />);

    expect(screen.queryByTestId("replay-message")).not.toBeInTheDocument();
  });

  it("holds a placeholder space until the scene is drawn, then uses the scene's height", async () => {
    let resolveScene!: (scene: unknown) => void;
    mockGetInitialScene.mockReturnValueOnce(new Promise((resolve) => { resolveScene = resolve; }));

    render(<ReplayViewer gameId="1" recording={[FIRST]} />);
    const canvas = screen.getByTestId("replay-canvas");
    expect(canvas).toHaveAttribute("data-empty");

    await act(async () => resolveScene({ setup: TEST_SETUP, renderables: [map, ship] }));

    await waitFor(() => expect(canvas).not.toHaveAttribute("data-empty"));
    expect(canvas).toHaveStyle({ height: "200px" });
  });

  it("tells the loader when the recording cannot be drawn", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    try {
      mockGetInitialScene.mockRejectedValueOnce(new Error("no map"));
      const onLoadError = jest.fn();

      render(<ReplayViewer gameId="1" onLoadError={onLoadError} />);

      await waitFor(() => expect(onLoadError).toHaveBeenCalledTimes(1));
    } finally {
      errorSpy.mockRestore();
    }
  });

  it("does not report a failure after it was unmounted", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    try {
      let rejectScene!: (error: Error) => void;
      mockGetInitialScene.mockReturnValueOnce(new Promise((_, reject) => { rejectScene = reject; }));
      const onLoadError = jest.fn();

      const { unmount } = render(<ReplayViewer gameId="1" onLoadError={onLoadError} />);
      unmount();
      await act(async () => rejectScene(new Error("no map")));

      expect(errorSpy).toHaveBeenCalled();
      expect(onLoadError).not.toHaveBeenCalled();
    } finally {
      errorSpy.mockRestore();
    }
  });

  it("keeps every control disabled when the recording cannot be drawn", async () => {
    const errorSpy = jest.spyOn(console, "error").mockImplementation(() => undefined);
    try {
      mockGetInitialScene.mockRejectedValueOnce(new Error("no map"));
      const onLoadError = jest.fn();

      render(<ReplayViewer gameId="1" onLoadError={onLoadError} />);
      await waitFor(() => expect(onLoadError).toHaveBeenCalled());

      for (const name of ["Step back", "Go to start", "Play", "Go to end", "Step forward", "Speed 1x"]) {
        expect(screen.getByRole("button", { name })).toBeDisabled();
      }
    } finally {
      errorSpy.mockRestore();
    }
  });

  it("disables the speed menu until the replay has loaded", async () => {
    let resolveScene!: (scene: unknown) => void;
    mockGetInitialScene.mockReturnValueOnce(new Promise((resolve) => { resolveScene = resolve; }));

    render(<ReplayViewer gameId="1" recording={[FIRST]} />);
    const speed = screen.getByRole("button", { name: "Speed 1x" });
    expect(speed).toBeDisabled();

    await act(async () => resolveScene({ setup: TEST_SETUP, renderables: [map, ship] }));

    await waitFor(() => expect(speed).toBeEnabled());
  });
});
