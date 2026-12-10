// AI contribution: No substantial AI-generated code
import { test, expect } from "@playwright/test";
import { MOCK_SCENE } from "../src/app/viewer/mockScene";
import { RenderableType, type GameRenderable, type RenderableChange } from "../src/shared/renderable";

const flag: GameRenderable = {
  id: "flag",
  position: [2, 2],
  assetPath: "/sprites/flag.svg",
  size: [1, 1],
  rotation: 0,
  type: RenderableType.DECORATION,
  layer: 3
};

//starts with the mock scene then flag shows up and moves once
const RECORDING: RenderableChange[] = [
  { index: 0, changes: MOCK_SCENE },
  { index: 1, changes: [flag] },
  { index: 2, changes: [{ ...flag, position: [3, 2] }] },
];

test("replay viewer draws a saved recording and the controls step through it", async ({ page }) => {
  // there's no game server in e2e so we fake the replay API route
  await page.route("**/api/viewer/replay/1-test", (route) => route.fulfill({ json: RECORDING }));
  await page.goto("/replay/1-test");
  await page.getByRole("button", { name: "Skip tutorial" }).click();

  await expect(page.locator('[data-testid="replay-canvas"] canvas')).toBeVisible();

  const stepForward = page.getByRole("button", { name: "Step forward" });
  const stepBack = page.getByRole("button", { name: "Step back" });
  await expect(stepForward).toBeEnabled();
  await expect(stepBack).toBeDisabled();

  await stepForward.click();
  await expect(stepBack).toBeEnabled();
  await stepForward.click();
  //only 2 steps after the first scene so we're at the end now
  await expect(stepForward).toBeDisabled();

  await stepBack.click();
  await expect(stepForward).toBeEnabled();
});
