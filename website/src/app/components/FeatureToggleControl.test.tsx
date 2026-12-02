/* AI contribution: 50% or more AI-generated - used for proper test coverage */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import FeatureToggleControl from "./FeatureToggleControl";
import { SUBMISSIONS_PAUSED_FEATURE, TEST_FEATURE } from "@/shared/features";

const mockFetch = jest.fn();

beforeEach(() => {
  mockFetch.mockReset();
  global.fetch = mockFetch as unknown as typeof fetch;
});

describe("FeatureToggleControl", () => {
  it("pauses and reopens submissions through the shared settings endpoint", async () => {
    mockFetch
      .mockResolvedValueOnce({ ok: true, json: async () => ({ enabled: true }) })
      .mockResolvedValueOnce({ ok: true, json: async () => ({ enabled: false }) });
    render(<FeatureToggleControl feature={SUBMISSIONS_PAUSED_FEATURE} initialEnabled={false} />);
    const control = screen.getByRole("switch", { name: "Pause code submissions" });

    expect(screen.getByRole("status")).toHaveTextContent("Submissions are open");
    fireEvent.click(control);
    await waitFor(() => expect(control).toBeChecked());
    expect(screen.getByRole("status")).toHaveTextContent("Submissions are paused");
    expect(mockFetch).toHaveBeenNthCalledWith(1, "/api/settings/features/submissions-paused", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ enabled: true }),
    });

    fireEvent.click(control);
    await waitFor(() => expect(control).not.toBeChecked());
    expect(screen.getByRole("status")).toHaveTextContent("Submissions are open");
    expect(mockFetch).toHaveBeenNthCalledWith(2, "/api/settings/features/submissions-paused", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ enabled: false }),
    });
  });

  it("shows the current setting", () => {
    render(
      <FeatureToggleControl feature={TEST_FEATURE} initialEnabled={false} />,
    );

    expect(screen.getByRole("status")).toHaveTextContent(
      "Participant access: Disabled",
    );
    expect(
      screen.getByRole("switch", { name: "Test feature" }),
    ).not.toBeChecked();
  });

  it("updates the setting through the protected website endpoint", async () => {
    mockFetch.mockResolvedValue({
      ok: true,
      json: async () => ({ enabled: true }),
    });
    render(
      <FeatureToggleControl feature={TEST_FEATURE} initialEnabled={false} />,
    );

    fireEvent.click(screen.getByRole("switch", { name: "Test feature" }));

    await waitFor(() =>
      expect(screen.getByRole("status")).toHaveTextContent(
        "Participant access: Enabled",
      ),
    );
    expect(screen.getByRole("switch", { name: "Test feature" })).toBeChecked();
    expect(mockFetch).toHaveBeenCalledWith("/api/settings/features/test-feature", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ enabled: true }),
    });
  });

  it("shows an error without changing state when an update fails", async () => {
    mockFetch.mockResolvedValue({
      ok: false,
      json: async () => ({ error: "Game server unavailable" }),
    });
    render(
      <FeatureToggleControl feature={TEST_FEATURE} initialEnabled={false} />,
    );

    fireEvent.click(screen.getByRole("switch", { name: "Test feature" }));

    expect(await screen.findByText("Game server unavailable")).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent(
      "Participant access: Disabled",
    );
    expect(screen.getByRole("switch", { name: "Test feature" })).not.toBeChecked();
  });

  it("shows unavailable settings and allows retrying", async () => {
    mockFetch.mockResolvedValue({
      ok: true,
      json: async () => ({ enabled: true }),
    });
    render(<FeatureToggleControl feature={TEST_FEATURE} initialEnabled={null} />);

    expect(screen.getByRole("status")).toHaveTextContent("Participant access: Unavailable");
    expect(screen.getByRole("alert")).toHaveTextContent("Could not read the game server setting.");
    fireEvent.click(screen.getByRole("switch", { name: "Test feature" }));

    await waitFor(() =>
      expect(screen.getByRole("switch", { name: "Test feature" })).toBeChecked(),
    );
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});
