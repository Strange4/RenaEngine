/**
 * @jest-environment node
 */
// AI contribution: No substantial AI-generated code
import { NextRequest } from "next/server";
import { Role } from "@/shared/token";
import { GET } from "./replay";

const mockGetSession = jest.fn();
jest.mock("@/server/lib/session", () => ({
  getSession: () => mockGetSession(),
}));

const mockFetchReplay = jest.fn();
jest.mock("@/server/lib/replay-viewer", () => ({
  fetchReplay: (...args: unknown[]) => mockFetchReplay(...args),
}));

const admin = { role: Role.Admin, token: "ADMIN-secret" };
const participant42 = {
  role: Role.Participant,
  participantId: 42,
  token: "PARTICIPANT-42-secret",
};
const RECORDING = '[{"index":0,"changes":[]}]';

const request = (replayId = "42-test") =>
  new NextRequest(`http://localhost/api/viewer/replay/${replayId}`);

const found = () => ({
  status: "found",
  body: new Response(RECORDING).body,
});

describe("GET /api/viewer/replay/[replayId]", () => {
  beforeEach(() => {
    mockGetSession.mockReset();
    mockFetchReplay.mockReset();
  });

  it("returns 401 when not logged in", async () => {
    mockGetSession.mockResolvedValue(null);

    const response = await GET(request(), "42-test");

    expect(response.status).toBe(401);
    expect(await response.json()).toEqual({ error: "Not authenticated" });
    expect(mockFetchReplay).not.toHaveBeenCalled();
  });

  it("returns 403 for another participant's replay", async () => {
    mockGetSession.mockResolvedValue({ ...participant42, participantId: 7 });

    const response = await GET(request(), "42-test");

    expect(response.status).toBe(403);
    expect(await response.json()).toEqual({
      error: "You can only view your own replays unless you are an admin",
    });
    expect(mockFetchReplay).not.toHaveBeenCalled();
  });

  it("returns the participant's own replay", async () => {
    mockGetSession.mockResolvedValue(participant42);
    mockFetchReplay.mockResolvedValue(found());
    const req = request();

    const response = await GET(req, "42-test");

    expect(response.status).toBe(200);
    expect(mockFetchReplay).toHaveBeenCalledWith("42-test", req.signal);
    expect(response.headers.get("Content-Type")).toBe("application/json");
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    expect(await response.text()).toBe(RECORDING);
  });

  it("lets admins view any replay", async () => {
    mockGetSession.mockResolvedValue(admin);
    mockFetchReplay.mockResolvedValue(found());

    const response = await GET(request("13-test"), "13-test");

    expect(response.status).toBe(200);
    expect(mockFetchReplay).toHaveBeenCalledWith("13-test", expect.anything());
  });

  it.each(["abc", "42", "42-test-2", "../42-test", "-test"])(
    "returns 404 without calling the game server for the malformed ID %p",
    async (replayId) => {
      mockGetSession.mockResolvedValue(admin);

      const response = await GET(request(), replayId);

      expect(response.status).toBe(404);
      expect(await response.json()).toEqual({ error: "Replay not found" });
      expect(mockFetchReplay).not.toHaveBeenCalled();
    },
  );

  it("returns 404 when the replay does not exist", async () => {
    mockGetSession.mockResolvedValue(participant42);
    mockFetchReplay.mockResolvedValue({ status: "not-found" });

    const response = await GET(request(), "42-test");

    expect(response.status).toBe(404);
    expect(await response.json()).toEqual({ error: "Replay not found" });
  });

  it("returns 502 when the game server cannot be reached", async () => {
    mockGetSession.mockResolvedValue(participant42);
    mockFetchReplay.mockResolvedValue({ status: "unreachable" });

    const response = await GET(request(), "42-test");

    expect(response.status).toBe(502);
    expect(await response.json()).toEqual({
      error: "Could not reach the game server",
    });
  });
});
