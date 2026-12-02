// AI contribution: Below 50% AI-generated
import { expect, test } from "@playwright/test";
import { emptyZip } from "../src/test-utils/zip";

test.beforeEach(async ({ context }) => {
  await context.addCookies([
    {
      name: "session_token",
      value: "PARTICIPANT-42-secret",
      url: "http://localhost:3000",
    },
  ]);
});

test("participant validates and uploads a code archive", async ({ page }) => {
  let uploaded = false;
  await page.route("**/api/upload", async (route) => {
    uploaded = true;
    await route.fulfill({ status: 202, contentType: "application/json", body: '{}' });
  });
  await page.goto("/participant");
  await page.waitForLoadState("networkidle");

  await page.getByLabel("Project archive").setInputFiles({
    name: "agent.zip",
    mimeType: "application/zip",
    buffer: Buffer.from(emptyZip(["main.ts"])),
  });
  await expect(page.getByText("Selected: agent.zip")).toBeVisible();

  await page.getByRole("button", { name: "Upload submission" }).click();

  await expect(page.getByText("agent.zip was uploaded successfully.")).toBeVisible();
  expect(uploaded).toBe(true);
});

test("participant sees validation errors before an invalid file is sent", async ({ page }) => {
  let uploadRequests = 0;
  await page.route("**/api/upload", async (route) => {
    uploadRequests += 1;
    await route.abort();
  });
  await page.goto("/participant");
  await page.waitForLoadState("networkidle");

  await page.getByLabel("Project archive").setInputFiles({
    name: "agent.txt",
    mimeType: "text/plain",
    buffer: Buffer.from("not a zip"),
  });

  await expect(page.getByText("Select a ZIP archive to upload")).toBeVisible();
  await expect(page.getByRole("button", { name: "Upload submission" })).toBeDisabled();
  expect(uploadRequests).toBe(0);
});

test("admin pauses and reopens participant submissions", async ({ browser, page }) => {
  const admin = await browser.newPage();
  await admin.context().addCookies([
    { name: "session_token", value: "ADMIN-playwright", url: "http://localhost:3000" },
  ]);
  const control = admin.getByRole("switch", { name: "Pause code submissions" });
  const uploadPanel = page.getByRole("region", { name: "Upload submission" });
  const banner = uploadPanel.getByRole("status");

  await admin.goto("/admin");
  await expect(control).toBeEnabled();
  await expect(control).not.toBeChecked();

  try {
    await control.click();
    await expect(control).toBeChecked();
    await page.goto("/participant");
    await expect(banner).toHaveText("Code submissions are temporarily paused by an administrator.");
    await expect(uploadPanel.getByLabel("Project archive")).toBeDisabled();
    await expect(uploadPanel.getByRole("button", { name: "Upload submission" })).toBeDisabled();
  } finally {
    if (await control.isChecked()) {
      await control.click();
      await expect(control).not.toBeChecked();
    }
    await admin.close();
  }

  await page.reload();
  await expect(uploadPanel.getByLabel("Project archive")).toBeEnabled();
  await expect(banner).toHaveCount(0);
});
