// AI contribution: No substantial AI-generated code
export const GAME_SERVER_URL = "https://game-server.example/base";

// For it.each: the base URL with and without a trailing slash.
export const GAME_SERVER_URL_CASES: [string, string][] = [
  ["without a trailing slash", GAME_SERVER_URL],
  ["with a trailing slash", `${GAME_SERVER_URL}/`],
];

// Call at the top of a test file. Before each test, fetch becomes a fresh mock
// and GAME_SERVER_URL points to a fake address. The original URL comes back
// after the file's tests.
export function mockGameServer(): jest.Mock {
  const mockFetch = jest.fn();
  const originalUrl = process.env.GAME_SERVER_URL;

  beforeEach(() => {
    mockFetch.mockReset();
    global.fetch = mockFetch as unknown as typeof fetch;
    process.env.GAME_SERVER_URL = GAME_SERVER_URL;
  });

  afterAll(() => {
    if (originalUrl === undefined) {
      delete process.env.GAME_SERVER_URL;
    } else {
      process.env.GAME_SERVER_URL = originalUrl;
    }
  });

  return mockFetch;
}
