/**
 * @jest-environment node
 */
// AI contribution: No substantial AI-generated code
import { fetchReplay } from "./replay-viewer";

const mockFetch = jest.fn();
const originalGameServerUrl = process.env.GAME_SERVER_URL;
const RECORDING = '[{"index":0,"changes":[]}]';

const signal = () => new AbortController().signal;

beforeEach(() => {
  mockFetch.mockReset();
  global.fetch = mockFetch as unknown as typeof fetch;
  process.env.GAME_SERVER_URL = "https://game-server.example/base";
});

afterAll(() => {
  if (originalGameServerUrl === undefined) {
    delete process.env.GAME_SERVER_URL;
  } else {
    process.env.GAME_SERVER_URL = originalGameServerUrl;
  }
});

describe("fetchReplay", () => {
  it.each([
    ["without a trailing slash", "https://game-server.example/base"],
    ["with a trailing slash", "https://game-server.example/base/"],
  ])("requests the replay when the base URL is %s", async (_, baseUrl) => {
    process.env.GAME_SERVER_URL = baseUrl;
    const response = new Response(RECORDING);
    const abortSignal = signal();
    mockFetch.mockResolvedValue(response);

    await expect(fetchReplay("42-test", abortSignal)).resolves.toEqual({
      status: "found",
      body: response.body,
    });
    expect(mockFetch).toHaveBeenCalledWith(
      "https://game-server.example/base/render/replay/42-test",
      { headers: { Accept: "application/json" }, signal: abortSignal },
    );
  });

  it("encodes the replay ID in the URL", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 404 }));

    await fetchReplay("../secret", signal());

    expect(mockFetch).toHaveBeenCalledWith(
      "https://game-server.example/base/render/replay/..%2Fsecret",
      expect.anything(),
    );
  });

  it("reports not-found when the game server has no such replay", async () => {
    mockFetch.mockResolvedValue(
      new Response("Replay '42-test' not found", { status: 404 }),
    );

    await expect(fetchReplay("42-test", signal())).resolves.toEqual({
      status: "not-found",
    });
  });

  it("reports unreachable when the game server responds with another error", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 500 }));

    await expect(fetchReplay("42-test", signal())).resolves.toEqual({
      status: "unreachable",
    });
  });

  it("reports unreachable when a successful response has no body", async () => {
    mockFetch.mockResolvedValue(new Response(null, { status: 200 }));

    await expect(fetchReplay("42-test", signal())).resolves.toEqual({
      status: "unreachable",
    });
  });

  it("reports unreachable when the request fails", async () => {
    mockFetch.mockRejectedValue(new TypeError("fetch failed"));

    await expect(fetchReplay("42-test", signal())).resolves.toEqual({
      status: "unreachable",
    });
  });

  it("reports unreachable without making a request when the game server URL is missing", async () => {
    delete process.env.GAME_SERVER_URL;

    await expect(fetchReplay("42-test", signal())).resolves.toEqual({
      status: "unreachable",
    });
    expect(mockFetch).not.toHaveBeenCalled();
  });
});
