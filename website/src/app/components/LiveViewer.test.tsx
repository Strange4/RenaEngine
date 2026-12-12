// AI contribution: Below 50% AI-generated
import { act, render, screen, waitFor } from "@testing-library/react";
import { Sprite, Container } from "pixi.js";
import { AssetLoader } from "@/app/viewer/assetLoader";
import { RenderableChangeProcessor } from "@/app/viewer/renderableChangeProcessor";
import { getSceneSource } from "@/app/viewer/sceneSource";
import { SSERenderableChangeSource } from "@/app/viewer/renderableChangeSource";
import {
  RenderableType,
  type GameRenderable,
  type ViewerSetup,
} from "@/shared/renderable";
import { ConnectionState } from "@/shared/connectionStates";
import LiveViewer from "./LiveViewer";

const TEST_VIEWER_SETUP: ViewerSetup = {
  tileSize: 32,
  resolution: [800, 600],
};

const TEST_SCENE: GameRenderable[] = [
  {
    id: "map",
    position: [0, 0],
    assetPath: "/sprites/map.png",
    size: [20, 15],
    type: RenderableType.MAP,
    layer: 0,
  },
  {
    id: "test-sprite",
    position: [2, 2],
    assetPath: "/sprites/rena.png",
    size: [3, 3],
    rotation: 0,
    type: RenderableType.OBJECT,
    layer: 1,
  },
  {
    id: "test-sprite-two",
    position: [0, 0],
    assetPath: "/sprites/ship1.png",
    size: [3, 3],
    rotation: 0,
    type: RenderableType.OBJECT,
    layer: 2,
  },
];

const mockInit = jest.fn();

jest.mock("pixi.js", () => {
  const appInstances: any[] = [];
  const containerInstances: any[] = [];
  const spriteInstances: any[] = [];

  const MockContainer = jest.fn().mockImplementation(() => {
    const container = {
      label: "",
      sortableChildren: false,
      addChild: jest.fn(),
    };

    containerInstances.push(container);
    return container;
  });

  const MockApplication = jest.fn().mockImplementation(() => {
    const app = {
      canvas: document.createElement("canvas"),
      screen: { width: 800, height: 600 },
      init: mockInit,
      destroy: jest.fn(),
      renderer: { resize: jest.fn() },
      stage: new MockContainer(),
      ticker: {add: jest.fn()},
    };

    appInstances.push(app);
    return app;
  });

  const MockSprite = jest.fn().mockImplementation((texture) => {

    const position ={
      x: 0,
      y: 0,
      set: jest.fn((x: number, y:number) =>{
        position.x = x;
        position.y = y;
      }),
    };
    const sprite = {
      texture,
      position,
      anchor: { set: jest.fn() },
      zIndex: 0,
      width: 0,
      height: 0,
      angle:0,
      destroy: jest.fn(),
    };

    spriteInstances.push(sprite);
    return sprite;
  });

  return {
    Application: MockApplication,
    Container: MockContainer,
    Sprite: MockSprite,
    __appInstances: appInstances,
    __containerInstances: containerInstances,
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

jest.mock("@/app/viewer/renderableChangeSource", () => ({
  SSERenderableChangeSource: jest.fn().mockImplementation(() => ({
    setChangeListener: jest.fn(),
    getAllChanges: jest.fn().mockReturnValue([]),
    close: jest.fn(),
  })),
}));

// Uses the real processor, wrapped so tests can get the one the viewer created
jest.mock("@/app/viewer/renderableChangeProcessor", () => {
  const actual = jest.requireActual("@/app/viewer/renderableChangeProcessor");
  return {
    RenderableChangeProcessor: jest.fn(
      (...args: unknown[]) => new actual.RenderableChangeProcessor(...args),
    ),
  };
});

const getViewerProcessor = () =>
  (RenderableChangeProcessor as unknown as jest.Mock).mock.results[0]
    .value as RenderableChangeProcessor;

const getPixiMocks = () =>
  jest.requireMock("pixi.js") as {
    __appInstances: Array<{
      canvas: HTMLCanvasElement;
      screen: { width: number; height: number };
      init: jest.Mock;
      destroy: jest.Mock;
      renderer: { on: jest.Mock; resize: jest.Mock };
      stage: { addChild: jest.Mock };
      ticker: {add: jest.Mock};
    }>;
    __containerInstances: Array<{
      label: string;
      sortableChildren: boolean;
      addChild: jest.Mock;
    }>;
    __spriteInstances: Array<{
      texture: unknown;
      position: { set: jest.Mock };
      anchor: { set: jest.Mock };
      zIndex: number;
      width: number;
      height: number;
      destroy: jest.Mock;
    }>;
  };

describe("LiveViewer", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    delete (globalThis as { ResizeObserver?: unknown }).ResizeObserver;

    const mocks = getPixiMocks();
    mocks.__appInstances.length = 0;
    mocks.__containerInstances.length = 0;
    mocks.__spriteInstances.length = 0;

    mockInit.mockResolvedValue(undefined);
    mockGetInitialScene.mockResolvedValue({
      setup: TEST_VIEWER_SETUP,
      renderables: TEST_SCENE,
    });
  });

  it("renders the viewer container using the map aspect ratio", async () => {
    render(<LiveViewer gameId="1" />);

    const viewer = screen.getByTestId("live-viewer");

    expect(viewer).toBeInTheDocument();
    expect(viewer).toHaveClass("live-viewer-canvas");

    await waitFor(() => {
      expect(viewer).toHaveStyle({
        height: "600px",
      });
    });
  });

  it("loads the initial scene from the game's scene source", async () => {
    render(<LiveViewer gameId="42" />);

    await waitFor(() => {
      expect(mockGetInitialScene).toHaveBeenCalledTimes(1);
    });

    expect(SSERenderableChangeSource).toHaveBeenCalledWith(
      "/api/viewer/sse/42",
      undefined,
      expect.any(Function),
    );
    expect(getSceneSource).toHaveBeenCalledWith((SSERenderableChangeSource as jest.Mock).mock.results[0].value);
  });

  it("displays connection states reported by the SSE source", async () => {
    render(<LiveViewer gameId="1" />);

    const viewer = screen.getByTestId("live-viewer");
    const status = screen.getByRole("status");
    const onStatusChange = (SSERenderableChangeSource as jest.Mock).mock.calls[0][2];

    expect(viewer.parentElement).toHaveClass("live-viewer-frame");
    expect(status.parentElement).toBe(viewer.parentElement);
    expect(status.previousElementSibling).toBe(viewer);
    expect(status).toHaveTextContent(ConnectionState.CONNECTING);
    expect(status).toHaveAttribute("data-state", "connecting");

    act(() => onStatusChange(ConnectionState.CONNECTED));

    expect(status).toHaveTextContent(ConnectionState.CONNECTED);
    expect(status).toHaveAttribute("data-state", "connected");

    await waitFor(() => {
      expect(getPixiMocks().__appInstances[0].stage.addChild).toHaveBeenCalledTimes(1);
    });
  });

  it.each([
    ["missing", []],
    ["non-map", [{ ...TEST_SCENE[1] }]],
  ])("logs an error when the initial %s renderable is invalid", async (_case, renderables) => {
    const error = new Error("The initial change must include a map renderable");
    const logSpy = jest.spyOn(console, "log").mockImplementation(() => {});
    mockGetInitialScene.mockResolvedValueOnce({ renderables });

    try {
      render(<LiveViewer gameId="1" />);
      await waitFor(() => {
        expect(logSpy).toHaveBeenCalledWith(error);
      });
    } finally {
      logSpy.mockRestore();
    }
  });

  it("logs an error when the map has an invalid tile resolution", async () => {
    const error = new Error("The initial map must have a positive tile resolution");
    const logSpy = jest.spyOn(console, "log").mockImplementation(() => {});
    mockGetInitialScene.mockResolvedValueOnce({
      renderables: [{ ...TEST_SCENE[0], size: [0, 15] }],
    });

    try {
      render(<LiveViewer gameId="1" />);
      await waitFor(() => {
        expect(logSpy).toHaveBeenCalledWith(error);
      });
    } finally {
      logSpy.mockRestore();
    }
  });

  it("uses the scene resolution when the browser width is unavailable", async () => {
    const originalGetBoundingClientRect = HTMLElement.prototype.getBoundingClientRect;
    Object.defineProperty(HTMLElement.prototype, "clientWidth", {
      configurable: true,
      value: 0,
    });
    jest.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockReturnValue({
      width: 0,
    } as DOMRect);

    try {
      render(<LiveViewer gameId="1" />);
      await waitFor(() => {
        expect(getPixiMocks().__appInstances[0].init).toHaveBeenCalledWith(
          expect.objectContaining({ width: 800, height: 600 }),
        );
      });
    } finally {
      Object.defineProperty(HTMLElement.prototype, "clientWidth", {
        configurable: true,
        value: 0,
      });
      HTMLElement.prototype.getBoundingClientRect = originalGetBoundingClientRect;
    }
  });

  it("resizes Pixi and the canvas when the browser layout changes", async () => {
    let resize!: (entries: Array<{ contentRect: { width: number } }>) => void;
    const observe = jest.fn();
    const disconnect = jest.fn();
    (globalThis as { ResizeObserver?: unknown }).ResizeObserver = class {
      constructor(callback: typeof resize) {
        resize = callback;
      }
      observe = observe;
      disconnect = disconnect;
    };

    render(<LiveViewer gameId="1" />);
    await waitFor(() => {
      expect(observe).toHaveBeenCalled();
    });

    await act(async () => {
      resize([{ contentRect: { width: 400 } }]);
    });

    expect(getPixiMocks().__appInstances[0].renderer.resize).toHaveBeenCalledWith(400, 300);
  });

  it("does not set up PixiJS if unmounted while the scene is loading", async () => {
    let resolveScene!: (scene: unknown) => void;

    mockGetInitialScene.mockReturnValue(
      new Promise((resolve) => {
        resolveScene = resolve;
      }),
    );

    const { unmount } = render(<LiveViewer gameId="1" />);
    const app = getPixiMocks().__appInstances[0];

    unmount();

    await act(async () => {
      resolveScene({ setup: TEST_VIEWER_SETUP, renderables: TEST_SCENE });
    });

    expect(app.init).not.toHaveBeenCalled();
    expect(app.destroy).not.toHaveBeenCalled();
    expect(Container).toHaveBeenCalledTimes(1);
    expect((SSERenderableChangeSource as jest.Mock).mock.results[0].value.close).toHaveBeenCalled();
  });

  it("initializes PixiJS and adds a centered sprite", async () => {
    const { container } = render(<LiveViewer gameId="1" />);

    const viewer = screen.getByTestId("live-viewer");

    await waitFor(() => {
      expect(viewer.querySelector("canvas")).not.toBeNull();
    });

    const { __appInstances, __spriteInstances, __containerInstances } =
      getPixiMocks();
    const app = __appInstances[0];
    const stage = app.stage;

    const renderablesContainer = __containerInstances[1];

    expect(app.init).toHaveBeenCalledWith({
      width: 800,
      height: 600,
      background: "#1f2937",
      antialias: true,
    });

    expect(viewer).toContainElement(app.canvas);
    expect(container).toContainElement(viewer);

    expect(AssetLoader).toHaveBeenCalledTimes(1);
    // the stage plus a single container for every renderable
    expect(Container).toHaveBeenCalledTimes(2);

    expect(renderablesContainer.label).toBe("renderables");
    expect(renderablesContainer.sortableChildren).toBe(true);

    expect(stage.addChild).toHaveBeenCalledTimes(1);
    expect(stage.addChild).toHaveBeenCalledWith(renderablesContainer);

    expect(Sprite).toHaveBeenCalledTimes(3);

    expect(__spriteInstances).toHaveLength(3);

    const [, spriteOne, spriteTwo] = __spriteInstances;

    expect(spriteOne.texture).toBe("mock-texture");
    expect(spriteOne.position.set).toHaveBeenCalledWith(100, 100);
    expect(spriteOne.anchor.set).toHaveBeenCalledWith(1 / 6, 1 / 6);
    expect(spriteOne.zIndex).toBe(1);
    expect(spriteOne.width).toBe(120);
    expect(spriteOne.height).toBe(120);

    expect(spriteTwo.texture).toBe("mock-texture");
    expect(spriteTwo.position.set).toHaveBeenCalledWith(20, 20);
    expect(spriteTwo.anchor.set).toHaveBeenCalledWith(1 / 6, 1 / 6);
    expect(spriteTwo.zIndex).toBe(2);
    expect(spriteTwo.width).toBe(120);
    expect(spriteTwo.height).toBe(120);

    // every renderable, whatever its type, goes in the same container in scene order
    expect(renderablesContainer.addChild).toHaveBeenCalledTimes(3);
    expect(renderablesContainer.addChild).toHaveBeenNthCalledWith(1, __spriteInstances[0]);
    expect(renderablesContainer.addChild).toHaveBeenNthCalledWith(2, spriteOne);
    expect(renderablesContainer.addChild).toHaveBeenNthCalledWith(3, spriteTwo);
  });

  it("destroys the application when unmounted", async () => {
    const { unmount } = render(<LiveViewer gameId="1" />);

    const { __appInstances } = getPixiMocks();

    await waitFor(() => {
      expect(__appInstances[0].stage.addChild).toHaveBeenCalledTimes(1);
    });

    unmount();

    expect(__appInstances[0].destroy).toHaveBeenCalledWith(true, {
      children: true,
    });
  });

  it("destroys the application if unmounted while initialization is pending", async () => {
    let resolveInit!: () => void;

    const initPromise = new Promise<void>((resolve) => {
      resolveInit = resolve;
    });

    mockInit.mockReturnValue(initPromise);

    const { unmount } = render(<LiveViewer gameId="1" />);

    const { __appInstances } = getPixiMocks();
    const app = __appInstances[0];

    // init only starts once the scene has loaded
    await waitFor(() => {
      expect(app.init).toHaveBeenCalled();
    });

    unmount();

    await act(async () => {
      resolveInit();
      await initPromise;
    });

    await waitFor(() => {
      expect(app.destroy).toHaveBeenCalledWith(true, {
        children: true,
      });
    });

    expect(app.stage.addChild).not.toHaveBeenCalled();
  });

  it("does not create sprites if unmounted while assets are loading", async () => {
    let resolveAssets!: () => void;

    (AssetLoader as jest.Mock).mockImplementationOnce(() => ({
      loadFor: jest.fn(
        () =>
          new Promise<void>((resolve) => {
            resolveAssets = resolve;
          }),
      ),
      getTexture: jest.fn().mockReturnValue("mock-texture"),
    }));

    const { unmount } = render(<LiveViewer gameId="1" />);

    const { __appInstances } = getPixiMocks();
    const app = __appInstances[0];

    await waitFor(() => {
      expect(app.stage.addChild).toHaveBeenCalledTimes(1);
    });

    unmount();

    await act(async () => {
      resolveAssets();
    });

    expect(app.destroy).toHaveBeenCalledWith(true, {
      children: true,
    });
    expect(Sprite).not.toHaveBeenCalled();
  });

  it("removes the sprite when a change marks its renderable as removed", async () => {
    render(<LiveViewer gameId="1" />);

    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    const [, removedSprite, keptSprite] = getPixiMocks().__spriteInstances;

    await act(async () => {
      await getViewerProcessor().process({
        index: 1,
        changes: [{ ...TEST_SCENE[1], removed: true }],
      });
    });

    expect(removedSprite.destroy).toHaveBeenCalledTimes(1);
    expect(keptSprite.destroy).not.toHaveBeenCalled();
  });

  it("creates a sprite when a change introduces a new renderable", async () => {
    render(<LiveViewer gameId="1" />);

    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    const newRenderable: GameRenderable = {
      id: "new-flag",
      position: [4, 1],
      assetPath: "/sprites/flag.svg",
      size: [1, 1],
      type: RenderableType.DECORATION,
      layer: 5,
    };

    await act(async () => {
      await getViewerProcessor().process({
        index: 1,
        changes: [newRenderable],
      });
    });

    const assets = (AssetLoader as jest.Mock).mock.results[0].value as {
      loadFor: jest.Mock;
    };
    expect(assets.loadFor).toHaveBeenLastCalledWith([newRenderable]);

    const { __spriteInstances, __containerInstances } = getPixiMocks();
    expect(__spriteInstances).toHaveLength(4);

    const created = __spriteInstances[3];
    expect(created.texture).toBe("mock-texture");
    expect(created.position.set).toHaveBeenCalledWith(180, 60);
    expect(created.zIndex).toBe(5);
    expect(created.width).toBe(40);
    expect(created.height).toBe(40);

    const renderablesContainer = __containerInstances[1];
    expect(renderablesContainer.addChild).toHaveBeenCalledWith(created);

    // the processor now tracks it alongside the initial scene
    expect(
      getViewerProcessor()
        .getCurrentState()
        .map(({ id }) => id),
    ).toEqual(["map", "test-sprite", "test-sprite-two", "new-flag"]);
  });

  it("does not create the sprite if unmounted while its asset is loading", async () => {
    const { unmount } = render(<LiveViewer gameId="1" />);

    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    let resolveAsset!: () => void;
    const assets = (AssetLoader as jest.Mock).mock.results[0].value as {
      loadFor: jest.Mock;
    };
    assets.loadFor.mockReturnValueOnce(
      new Promise<void>((resolve) => {
        resolveAsset = resolve;
      }),
    );

    const pending = getViewerProcessor().process({
      index: 1,
      changes: [{ ...TEST_SCENE[1], id: "late-sprite" }],
    });

    // wait for the create handler to start loading the asset (first call was the initial scene)
    await waitFor(() => {
      expect(assets.loadFor).toHaveBeenCalledTimes(2);
    });

    unmount();

    await act(async () => {
      resolveAsset();
      await pending;
    });

    // only the two sprites from the initial scene
    expect(Sprite).toHaveBeenCalledTimes(3);
  });

  it("stops applying changes once the viewer is unmounted", async () => {
    const { unmount } = render(<LiveViewer gameId="1" />);

    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    const processor = getViewerProcessor();
    unmount();

    // a change arriving after unmount should not touch the destroyed app
    await act(async () => {
      await processor.process({
        index: 1,
        changes: [{ ...TEST_SCENE[1], removed: true }],
      });
    });

    expect(getPixiMocks().__spriteInstances[1].destroy).not.toHaveBeenCalled();
  });

  it("logs an error when PixiJS initialization fails", async () => {
    const error = new Error("Pixi initialization failed");
    const logSpy = jest.spyOn(console, "log").mockImplementation(() => {});

    mockInit.mockRejectedValueOnce(error);

    try {
      render(<LiveViewer gameId="1" />);

      await waitFor(() => {
        expect(logSpy).toHaveBeenCalledWith(error);
      });

      const { __appInstances, __containerInstances } = getPixiMocks();
      const app = __appInstances[0];

      expect(app.init).toHaveBeenCalledTimes(1);
      expect(app.stage.addChild).not.toHaveBeenCalled();

      expect(__containerInstances).toHaveLength(2);
    } finally {
      logSpy.mockRestore();
    }
  });

  it("updates a renderable", async()=>{

    render(<LiveViewer gameId="15" />);
    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    const [, oldShip, updatedShip] = getPixiMocks().__spriteInstances;

    //Say the change is a movement/displacement
    const displacement: GameRenderable = {...TEST_SCENE[1], position:[4,1]};
    await act(async() => {
      await getViewerProcessor().process({index:1, changes:[displacement]});
    });


    expect(oldShip.destroy).not.toHaveBeenCalled();
    expect(updatedShip.destroy).not.toHaveBeenCalled();
    const{__spriteInstances} = getPixiMocks();
    expect(getPixiMocks().__spriteInstances).toHaveLength(3);

    //Viewere registered ticker function simulates passing frames
    const tick = getPixiMocks().__appInstances[0].ticker.add.mock.calls[0][0];
    //halfway in the animation the sprite's properties are also halfway till their final state
    //initial is at 80,80  final is at 144,48
    tick({deltaMS: 100});
    expect(oldShip.position.set).toHaveBeenLastCalledWith(140,80);

    //at the end of the animation, it's at the final state
    tick({deltaMS: 100});
    expect(oldShip.position.set).toHaveBeenLastCalledWith(180,60); //some coordinate position for update
    expect(oldShip.position.set).toHaveBeenCalledWith(180, 60);
  });

  it("applies the changes that came in while setting up", async () => {
    const newFlag: GameRenderable = {
      id: "new-flag",
      position: [4, 1],
      assetPath: "/sprites/flag.svg",
      size: [1, 1],
      type: RenderableType.DECORATION,
      layer: 5,
    };
    (SSERenderableChangeSource as jest.Mock).mockImplementationOnce(() => ({
      setChangeListener: jest.fn(),
      getAllChanges: jest.fn().mockReturnValue([
        { index: 1, changes: TEST_SCENE },
        { index: 2, changes: [newFlag] },
      ]),
      close: jest.fn(),
    }));

    render(<LiveViewer gameId="1" />);

    // first change is the initial scene, only the second one gets applied
    await waitFor(() => {
      expect(Sprite).toHaveBeenCalledTimes(4);
    });
    expect(getViewerProcessor().getRenderable("new-flag")).toEqual(newFlag);
  });

  it("logs an error if a change from setup fails", async () => {
    const error = new Error("asset failed");
    const logSpy = jest.spyOn(console, "log").mockImplementation(() => {});
    (SSERenderableChangeSource as jest.Mock).mockImplementationOnce(() => ({
      setChangeListener: jest.fn(),
      getAllChanges: jest.fn().mockReturnValue([
        { index: 1, changes: TEST_SCENE },
        { index: 2, changes: [{ ...TEST_SCENE[1], id: "late-sprite" }] },
      ]),
      close: jest.fn(),
    }));
    (AssetLoader as jest.Mock).mockImplementationOnce(() => ({
      loadFor: jest.fn().mockResolvedValueOnce(undefined).mockRejectedValueOnce(error),
      getTexture: jest.fn().mockReturnValue("mock-texture"),
    }));

    try {
      render(<LiveViewer gameId="1" />);
      await waitFor(() => {
        expect(logSpy).toHaveBeenCalledWith(error);
      });
    } finally {
      logSpy.mockRestore();
    }
  });

  it("closes the SSE connection on unmount", async () => {
    const { unmount } = render(<LiveViewer gameId="1" />);
    await waitFor(() => {
      expect(RenderableChangeProcessor).toHaveBeenCalledTimes(1);
    });

    unmount();

    expect((SSERenderableChangeSource as jest.Mock).mock.results[0].value.close).toHaveBeenCalled();
  });
});
