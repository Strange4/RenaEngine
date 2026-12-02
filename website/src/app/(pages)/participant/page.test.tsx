/* AI contribution: 50% or more AI-generated - used for proper test coverage (specifically, ensuring proper mocking) */
import { render, screen, within } from "@testing-library/react";
import ParticipantPage from "./page";

const mockGetSession = jest.fn();
const mockGetFeatureAccess = jest.fn();
const mockGetFeatureSetting = jest.fn();

jest.mock("@/server/lib/session", () => ({
  getSession: () => mockGetSession(),
}));

jest.mock("@/server/lib/feature-access", () => ({
  getFeatureAccess: (featureKey: string) => mockGetFeatureAccess(featureKey),
}));

jest.mock("@/server/lib/game-server-settings", () => ({
  getFeatureSetting: (featureKey: string) => mockGetFeatureSetting(featureKey),
}));

jest.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`REDIRECT:${url}`);
  },
  useRouter: () => ({ replace: jest.fn(), refresh: jest.fn() }),
}));

jest.mock("@/app/components/AuthProvider", () => ({
  useAuth: () => ({ clear: jest.fn() }),
}));

describe("ParticipantPage", () => {
  beforeEach(() => {
    mockGetSession.mockReset();
    mockGetFeatureAccess.mockReset();
    mockGetFeatureSetting.mockReset().mockResolvedValue({ enabled: false });
    mockGetFeatureAccess.mockResolvedValue({
      status: "allowed",
      admin: false,
    });
  });

  it("renders the dashboard for a participant", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });

    render(await ParticipantPage());

    expect(
      screen.getByRole("heading", { name: "Welcome back, Participant #42" }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { name: "Starter SDK" }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole("heading", { name: "Upload submission" }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Download TypeScript SDK" }),
    ).toBeEnabled();
    expect(
      screen.getByRole("link", { name: "Open test feature" }),
    ).toHaveAttribute("href", "/test-feature");
    expect(
      screen.getByRole("link", { name: "Open live viewer" }),
    ).toHaveAttribute("href", "/live-viewer/42");
    expect(
      screen.getByRole("button", { name: "Log Out" }),
    ).toBeInTheDocument();
    expect(mockGetFeatureAccess).toHaveBeenCalledWith("sdk-downloads");
    expect(mockGetFeatureSetting).toHaveBeenCalledWith("submissions-paused");
    expect(screen.getByLabelText("Project archive")).toBeEnabled();
  });

  it.each([
    [{ enabled: true }, "Code submissions are temporarily paused by an administrator."],
    [null, "Could not verify submission availability. Please try again later."],
  ])("disables uploads when the submission setting is %j", async (setting, message) => {
    mockGetSession.mockResolvedValue({ role: "participant", participantId: 42 });
    mockGetFeatureSetting.mockResolvedValue(setting);

    render(await ParticipantPage());

    expect(screen.getByText(message)).toHaveAttribute("role", "status");
    expect(screen.getByLabelText("Project archive")).toBeDisabled();
    expect(screen.getByRole("button", { name: "Upload submission" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Download TypeScript SDK" })).toBeEnabled();
  });

  it("links to the signed-in participant's live viewer", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 7,
      token: "PARTICIPANT-7-secret",
    });

    render(await ParticipantPage());

    expect(
      screen.getByRole("link", { name: "Open live viewer" }),
    ).toHaveAttribute("href", "/live-viewer/7");
  });

  it("hides SDK download actions when the admin disables the feature", async () => {
    mockGetSession.mockResolvedValue({
      role: "participant",
      participantId: 42,
      token: "PARTICIPANT-42-secret",
    });
    mockGetFeatureAccess.mockResolvedValue({ status: "disabled" });

    render(await ParticipantPage());

    expect(
      screen.getByText("Starter SDK downloads are currently unavailable."),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: /Download .* SDK/ }),
    ).not.toBeInTheDocument();
  });

  it("redirects a logged-out visitor", async () => {
    mockGetSession.mockResolvedValue(null);

    await expect(ParticipantPage()).rejects.toThrow("REDIRECT:/login");
  });

  it("redirects an administrator", async () => {
    mockGetSession.mockResolvedValue({ role: "admin", token: "ADMIN-secret" });

    await expect(ParticipantPage()).rejects.toThrow("REDIRECT:/admin");
  });
});
