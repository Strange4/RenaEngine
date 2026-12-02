/**
 * @jest-environment node
 */
// AI contribution: Below 50% AI-generated
import { POST } from "./submission";
import { zipFile } from "@/test-utils/zip";

const mockGetSession = jest.fn();
const mockGetFeatureSetting = jest.fn();
const mockIsRegisteredParticipant = jest.fn();
const mockUploadSubmission = jest.fn();

const registeredToken = "PARTICIPANT-42-secret";

jest.mock("@/server/lib/session", () => ({
  getSession: () => mockGetSession(),
}));

jest.mock("@/server/lib/game-server-settings", () => ({
  getFeatureSetting: (featureKey: string) => mockGetFeatureSetting(featureKey),
}));

jest.mock("@/server/lib/user-store", () => ({
  isRegisteredParticipant: (participantId: number, token: string) =>
    mockIsRegisteredParticipant(participantId, token),
}));

jest.mock("@/server/lib/game-server-uploads", () => ({
  uploadSubmission: (participantId: number, file: File) =>
    mockUploadSubmission(participantId, file),
}));

function uploadRequest(file?: File): Request {
  const formData = new FormData();
  if (file) formData.append("file", file);
  return new Request("http://localhost/api/upload", {
    method: "POST",
    body: formData,
  });
}

beforeEach(() => {
  mockGetSession.mockReset();
  mockGetFeatureSetting.mockReset().mockResolvedValue({ enabled: false });
  mockIsRegisteredParticipant.mockReset();
  mockIsRegisteredParticipant.mockImplementation(
    (participantId: number, token: string) =>
      participantId === 42 && token === registeredToken,
  );
  mockUploadSubmission.mockReset();
});

describe("POST /api/upload", () => {
  it("rejects logged-out visitors", async () => {
    mockGetSession.mockResolvedValue(null);

    const response = await POST(uploadRequest());

    expect(response.status).toBe(401);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("rejects a token that is not registered", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-forged",
    });

    const response = await POST(uploadRequest(zipFile(["main.ts"])));

    expect(response.status).toBe(401);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("fails closed when the token store cannot be read", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockIsRegisteredParticipant.mockImplementation(() => {
      throw new Error("SQLITE_CANTOPEN");
    });
    const consoleError = jest.spyOn(console, "error").mockImplementation(() => {});

    const response = await POST(uploadRequest(zipFile(["main.ts"])));

    expect(response.status).toBe(503);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
    consoleError.mockRestore();
  });

  it("rejects administrators", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });

    const response = await POST(uploadRequest());

    expect(response.status).toBe(403);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("requires a non-empty archive", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await POST(uploadRequest());

    expect(response.status).toBe(400);
    expect(await response.json()).toEqual({
      error: "Select a ZIP archive to upload",
    });
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it.each([
    [{ enabled: true }, 403, "Code submissions are temporarily paused by an administrator."],
    [null, 503, "Could not verify submission availability. Please try again later."],
  ])("blocks uploads before reading the body when the setting is %j", async (setting, status, error) => {
    mockGetSession.mockResolvedValue({ role: "participant", participantId: 42, token: registeredToken });
    mockGetFeatureSetting.mockResolvedValue(setting);
    const request = uploadRequest(zipFile(["main.ts"]));

    const response = await POST(request);

    expect(response.status).toBe(status);
    expect(await response.json()).toEqual({ error });
    expect(mockGetFeatureSetting).toHaveBeenCalledWith("submissions-paused");
    expect(request.bodyUsed).toBe(false);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("reports a pause applied after the website checked the setting", async () => {
    mockGetSession.mockResolvedValue({ role: "participant", participantId: 42, token: registeredToken });
    mockUploadSubmission.mockResolvedValue(Response.json({ code: "submissions-paused" }, { status: 403 }));

    const response = await POST(uploadRequest(zipFile(["main.ts"])));

    expect(mockUploadSubmission).toHaveBeenCalledTimes(1);
    expect(response.status).toBe(403);
    expect(await response.json()).toEqual({ error: "Code submissions are temporarily paused by an administrator." });
  });

  it("uploads the archive using the participant session", async () => {
    const file = zipFile(["main.ts"]);
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockUploadSubmission.mockResolvedValue(
      new Response(null, { status: 202 }),
    );

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(202);
    expect(await response.json()).toEqual({ status: "accepted" });
    expect(mockUploadSubmission).toHaveBeenCalledTimes(1);
    expect(mockUploadSubmission.mock.calls[0][0]).toBe(42);
    expect(mockUploadSubmission.mock.calls[0][1]).toMatchObject({
      name: "agent.zip",
      size: file.size,
      type: "application/zip",
    });
  });

  it("reports when the game server cannot be reached", async () => {
    const file = zipFile(["main.ts"]);
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockUploadSubmission.mockResolvedValue(null);

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(502);
    expect(await response.json()).toEqual({
      error: "Could not reach the game server",
    });
  });

  it("preserves upload validation errors from the game server", async () => {
    const file = zipFile(["main.ts"]);
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockUploadSubmission.mockResolvedValue(
      new Response(null, { status: 413 }),
    );

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(413);
    expect(await response.json()).toEqual({
      error: "The selected ZIP exceeds the 8 MiB upload limit",
    });
  });

  it.each([
    [415, "Select a ZIP archive to upload"],
    [403, "The game server could not accept the submission"],
    [
      422,
      "Invalid ZIP structure.\nExpected:\nagent.zip\n└── main.ts\nmain.ts must be at the top level, not inside src/ or another folder.",
    ],
    [500, "The game server could not accept the submission"],
  ])("maps upstream status %i to a safe error", async (status, error) => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockUploadSubmission.mockResolvedValue(new Response(null, { status }));

    const response = await POST(uploadRequest(zipFile(["main.ts"])));

    expect(response.status).toBe(status);
    expect(await response.json()).toEqual({ error });
  });

  it("rejects oversized archives before forwarding them", async () => {
    const file = new File(["zip"], "agent.zip");
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    const request = new Request("http://localhost/api/upload", {
      method: "POST",
      headers: { "content-length": String(64 * 1024 * 1024) },
      body: (() => {
        const formData = new FormData();
        formData.append("file", file);
        return formData;
      })(),
    });

    const response = await POST(request);

    expect(response.status).toBe(413);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("rejects archives over the limit when no content length is sent", async () => {
    const file = new File([new ArrayBuffer(8 * 1024 * 1024 + 1)], "agent.zip");
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(413);
    expect(await response.json()).toEqual({
      error: "The selected ZIP exceeds the 8 MiB upload limit",
    });
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("stops reading oversized bodies when no content length is sent", async () => {
    const file = new File([new ArrayBuffer(8 * 1024 * 1024 + 128 * 1024)], "agent.zip");
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(413);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("rejects non-ZIP files without contacting the game server", async () => {
    const file = new File(["text"], "agent.txt", { type: "text/plain" });
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await POST(uploadRequest(file));

    expect(response.status).toBe(415);
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });

  it("rejects archives without main.ts", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    const response = await POST(uploadRequest(zipFile(["src/main.ts"])));

    expect(response.status).toBe(422);
    expect(await response.json()).toEqual({
      error:
        "Invalid ZIP structure.\nExpected:\nagent.zip\n└── main.ts\nmain.ts must be at the top level, not inside src/ or another folder.",
    });
    expect(mockUploadSubmission).not.toHaveBeenCalled();
  });
});
