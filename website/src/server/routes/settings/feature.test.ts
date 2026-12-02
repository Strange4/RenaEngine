/**
 * @jest-environment node
 */
// AI contribution: 50% or more AI-generated - used for proper test coverage & mocking
import { PUT } from "./feature";

const mockGetSession = jest.fn();
const mockUpdateFeatureSetting = jest.fn();
const adminToken = "ADMIN-secret";
const originalAdminToken = process.env.ADMIN_TOKEN;

jest.mock("@/server/lib/session", () => ({
  getSession: () => mockGetSession(),
}));

jest.mock("@/server/lib/game-server-settings", () => ({
  updateFeatureSetting: (featureKey: string, enabled: boolean) =>
    mockUpdateFeatureSetting(featureKey, enabled),
}));

function putSetting(body: unknown, featureKey = "test-feature") {
  return PUT(
    new Request(`http://localhost/api/settings/features/${featureKey}`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
    }),
    featureKey,
  );
}

beforeEach(() => {
  mockGetSession.mockReset();
  mockUpdateFeatureSetting.mockReset();
  process.env.ADMIN_TOKEN = adminToken;
});

afterEach(() => {
  if (originalAdminToken === undefined) delete process.env.ADMIN_TOKEN;
  else process.env.ADMIN_TOKEN = originalAdminToken;
});

describe("PUT /api/settings/features/[featureKey]", () => {
  it("rejects logged-out visitors", async () => {
    mockGetSession.mockResolvedValue(null);

    const response = await putSetting({ enabled: true });

    expect(response.status).toBe(401);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it("rejects participants", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await putSetting({ enabled: true });

    expect(response.status).toBe(403);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it("rejects unknown features", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });

    const response = await putSetting({ enabled: true }, "unknown");

    expect(response.status).toBe(404);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it.each(["ADMIN-fake", "ADMIN-forged"])("rejects an unverified admin session (%s)", async (token) => {
    mockGetSession.mockResolvedValue({ role: "admin", token });

    const response = await putSetting({ enabled: true }, "submissions-paused");

    expect(response.status).toBe(403);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it("blocks updates when no admin credential is configured", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: adminToken });
    delete process.env.ADMIN_TOKEN;

    const response = await putSetting({ enabled: true }, "submissions-paused");

    expect(response.status).toBe(502);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it("validates the request body", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });

    const response = await putSetting({ enabled: "yes" });

    expect(response.status).toBe(400);
    expect(mockUpdateFeatureSetting).not.toHaveBeenCalled();
  });

  it.each(["test-feature", "submissions-paused"])("allows an admin to update %s", async (featureKey) => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });
    mockUpdateFeatureSetting.mockResolvedValue({ enabled: true });

    const response = await putSetting({ enabled: true }, featureKey);

    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ enabled: true });
    expect(mockUpdateFeatureSetting).toHaveBeenCalledWith(featureKey, true);
  });

  it("reports an unavailable game server", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });
    mockUpdateFeatureSetting.mockResolvedValue(null);

    const response = await putSetting({ enabled: false });

    expect(response.status).toBe(502);
  });
});
