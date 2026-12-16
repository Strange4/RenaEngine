// AI contribution: No substantial AI-generated code
import { renderHook, waitFor } from "@testing-library/react";
import { RenderableType, type RenderableChange } from "@/shared/renderable";
import { fetchReplayRecording, useReplayRecording } from "./replayRecording";

const RECORDING: RenderableChange[] = [
  {
    index: 0,
    changes: [{ id: "map", position: [0, 0], assetPath: "/sprites/map.png", size: [10, 5], type: RenderableType.MAP, layer: 0 }]
  }
];

const mockFetch = jest.fn();
const originalFetch = global.fetch;

// fake response with only the parts fetchReplayRecording uses
function fakeResponse(status: number, body: unknown = RECORDING) {
  return {
    ok: status === 200,
    status,
    json: async () => body,
  };
}

beforeEach(() => {
  mockFetch.mockReset();
  global.fetch = mockFetch as unknown as typeof fetch;
});

afterAll(() => {
  global.fetch = originalFetch;
});

describe("fetchReplayRecording", () => {
  it("gets the recording from the replay API route", async () => {
    mockFetch.mockResolvedValue(fakeResponse(200));
    const signal = new AbortController().signal;

    const result = await fetchReplayRecording("42-test", signal);

    expect(result).toEqual({ state: "loaded", recording: RECORDING });
    expect(mockFetch).toHaveBeenCalledWith("/api/viewer/replay/42-test", { signal });
  });

  it("encodes the replay ID in the URL", async () => {
    mockFetch.mockResolvedValue(fakeResponse(404));

    await fetchReplayRecording("../42-test", new AbortController().signal);

    expect(mockFetch).toHaveBeenCalledWith("/api/viewer/replay/..%2F42-test", expect.anything());
  });

  it.each([401, 403, 404, 502])("fails with status %p when the route returns it", async (status) => {
    mockFetch.mockResolvedValue(fakeResponse(status));

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toEqual({ state: "failed", httpStatus: status });
  });

  it("fails with no status when the request doesn't go through", async () => {
    mockFetch.mockRejectedValue(new TypeError("Failed to fetch"));

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toEqual({ state: "failed", httpStatus: null });
  });

  it("fails with no status when the response isn't JSON", async () => {
    mockFetch.mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => {
        throw new SyntaxError("Unexpected token");
      },
    });

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toEqual({ state: "failed", httpStatus: null });
  });

  it("fails with no status when the response isn't a list of changes", async () => {
    mockFetch.mockResolvedValue(fakeResponse(200, { error: "not a recording" }));

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toEqual({ state: "failed", httpStatus: null });
  });
});

describe("useReplayRecording", () => {
  it("is loading at first, then returns the recording", async () => {
    mockFetch.mockResolvedValue(fakeResponse(200));

    const { result } = renderHook(() => useReplayRecording("42-test"));

    expect(result.current).toEqual({ state: "loading" });
    await waitFor(() => expect(result.current).toEqual({ state: "loaded", recording: RECORDING }));
  });

  it("returns the failure so the viewer can show it", async () => {
    mockFetch.mockResolvedValue(fakeResponse(404));

    const { result } = renderHook(() => useReplayRecording("42-test"));

    await waitFor(() => expect(result.current).toEqual({ state: "failed", httpStatus: 404 }));
  });

  it("cancels the old request and loads the new replay when the ID changes", async () => {
    let answerFirstRequest: (response: unknown) => void = () => {};
    mockFetch
      .mockReturnValueOnce(new Promise((resolve) => (answerFirstRequest = resolve)))
      .mockResolvedValueOnce(fakeResponse(404));

    const { result, rerender } = renderHook(({ id }) => useReplayRecording(id), {
      initialProps: { id: "42-test" }
    });
    const firstSignal: AbortSignal = mockFetch.mock.calls[0][1].signal;

    rerender({ id: "7-test" });

    expect(firstSignal.aborted).toBe(true);
    expect(mockFetch).toHaveBeenLastCalledWith("/api/viewer/replay/7-test", expect.anything());
    await waitFor(() => expect(result.current).toEqual({ state: "failed", httpStatus: 404 }));

    //the old replay answering late shouldn't change anything
    answerFirstRequest(fakeResponse(200));
    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(result.current).toEqual({ state: "failed", httpStatus: 404 });
  });

  it("shows loading instead of the old recording while the new replay loads", async () => {
    mockFetch.mockResolvedValueOnce(fakeResponse(200)).mockReturnValueOnce(new Promise(() => {}));

    const { result, rerender } = renderHook(({ id }) => useReplayRecording(id), {
      initialProps: { id: "42-test" }
    });
    await waitFor(() => expect(result.current.state).toBe("loaded"));

    rerender({ id: "7-test" });

    expect(result.current).toEqual({ state: "loading" });
  });

  it("cancels the request when the viewer closes", () => {
    mockFetch.mockReturnValue(new Promise(() => {}));

    const { unmount } = renderHook(() => useReplayRecording("42-test"));
    const signal: AbortSignal = mockFetch.mock.calls[0][1].signal;
    unmount();

    expect(signal.aborted).toBe(true);
  });
  //AI helped with tests 
  it.each([
    [401, "Not authenticated"],
    [403, "You can only view your own replays unless you are an admin"],
    [404, "Replay not found"],
    [502, "Could not reach the game server"],
  ])("keeps the route's error message for status %p", async (status, error) => {
    mockFetch.mockResolvedValue(fakeResponse(status, { error }));

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toEqual({ state: "failed", httpStatus: status, error });
  });

  it("fails without a message when the error response has none", async () => {
    mockFetch.mockResolvedValue({
      ok: false,
      status: 500,
      json: async () => {
        throw new SyntaxError("Unexpected end of JSON input");
      },
    });

    const result = await fetchReplayRecording("42-test", new AbortController().signal);

    expect(result).toStrictEqual({ state: "failed", httpStatus: 500 });
  });
});
