// AI contribution: No substantial AI-generated code
import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./tests",
  use: { baseURL: "http://localhost:3000" },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
  webServer: [
    {
      command: "node tests/fixtures/game-server.mjs",
      url: "http://127.0.0.1:5002/settings/features/submissions-paused",
    },
    {
      command: "npm run dev",
      url: "http://localhost:3000",
      env: {
        GAME_SERVER_URL: "http://127.0.0.1:5002",
        ADMIN_TOKEN: "ADMIN-playwright",
        DB_PATH: ":memory:",
      },
    },
  ],
});
