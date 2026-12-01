// AI contribution: Below 50% AI-generated
// Uses the real PixiJS Container so the draw order is the one Pixi actually renders

import { RenderableType, type GameRenderable, type ViewerSetup } from "@/shared/renderable";
import type { AssetLoader } from "./assetLoader";
import type { LiveViewRenderer as LiveViewRendererType } from "./liveViewRenderer";

// earcut (used by Pixi for triangulating graphics) is ESM only and can't load in Jest. Sprites don't need it
jest.doMock("earcut", () => ({ __esModule: true, default: jest.fn() }));
// jsdom has no canvas; Pixi probes it on load, so return no context instead of logging an error
HTMLCanvasElement.prototype.getContext = jest.fn(() => null) as never;

// Load PixiJS and the renderer after setting up the environment
const { Container, Texture } = require("pixi.js") as typeof import("pixi.js");
const { LiveViewRenderer } = require("./liveViewRenderer") as typeof import("./liveViewRenderer");

const viewerSetup: ViewerSetup = { tileSize: 32, resolution: [800, 600] };

const assetLoader = {
  loadFor: jest.fn().mockResolvedValue(undefined),
  getTexture: jest.fn(() => Texture.EMPTY),
} as unknown as AssetLoader;

function renderable(id: string, type: RenderableType, layer: number): GameRenderable {
  return { id, position: [0, 0], assetPath: "/sprites/test.png", size: [1, 1], rotation: 0, type, layer };
}

// Ids of the sprites in the order Pixi draws them (first = bottom)
function drawOrder(renderer: LiveViewRendererType, ids: string[]): string[] {
  const container = renderer.getContainer();
  container.sortChildren();
  return container.children.map((child) => ids.find((id) => renderer.getSprite(id) === child)!);
}

describe("LiveViewRenderer layering", () => {
  it("draws renderables by layer whatever their type", async () => {
    const renderer = new LiveViewRenderer(assetLoader, viewerSetup);
    const scene = [
      renderable("cloud", RenderableType.DECORATION, 0),
      renderable("ship", RenderableType.OBJECT, 2),
      renderable("map", RenderableType.MAP, 1),
    ];

    await renderer.renderScene(scene);

    expect(drawOrder(renderer, ["cloud", "ship", "map"])).toEqual(["cloud", "map", "ship"]);
  });

  it("draws renderables on the same layer in the order they were added (painter's algorithm)", async () => {
    const renderer = new LiveViewRenderer(assetLoader, viewerSetup);
    const ids = ["grass", "water", "flag", "ship"];

    await renderer.renderScene([
      renderable("grass", RenderableType.MAP, 0),
      renderable("water", RenderableType.MAP, 0),
      renderable("flag", RenderableType.DECORATION, 0),
      renderable("ship", RenderableType.OBJECT, 0),
    ]);

    expect(drawOrder(renderer, ids)).toEqual(ids);
  });

  it("redraws a renderable at its new layer after an update", async () => {
    const renderer = new LiveViewRenderer(assetLoader, viewerSetup);
    const ids = ["map", "ship", "cloud"];

    await renderer.renderScene([
      renderable("map", RenderableType.MAP, 0),
      renderable("ship", RenderableType.OBJECT, 1),
      renderable("cloud", RenderableType.DECORATION, 2),
    ]);
    expect(drawOrder(renderer, ids)).toEqual(["map", "ship", "cloud"]);

    // the ship moves above the cloud
    await renderer.updateGameRenderable(renderable("ship", RenderableType.OBJECT, 3));

    expect(drawOrder(renderer, ids)).toEqual(["map", "cloud", "ship"]);
  });

  it("adds a single container holding every renderable to the stage", async () => {
    const stage = new Container();
    const renderer = new LiveViewRenderer(assetLoader, viewerSetup);

    renderer.addContainerToStage(stage);
    await renderer.renderScene([
      renderable("map", RenderableType.MAP, 0),
      renderable("ship", RenderableType.OBJECT, 1),
      renderable("cloud", RenderableType.DECORATION, 2),
    ]);

    expect(stage.children).toEqual([renderer.getContainer()]);
    expect(renderer.getContainer().children).toHaveLength(3);
  });
});
