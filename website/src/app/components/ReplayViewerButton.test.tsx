/* AI contribution: Below 50% AI-generated */
import { fireEvent, render, screen } from "@testing-library/react";
import ReplayViewerButton from "./ReplayViewerButton";

const mockPush = jest.fn();

jest.mock("next/navigation", () => ({
  useRouter: () => ({ push: mockPush }),
}));

describe("ReplayViewerButton", () => {
  beforeEach(() => {
    mockPush.mockReset();
  });

  it("opens the replay for the given ID without showing an input", () => {
    render(<ReplayViewerButton replayId="12-test" />);

    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open replay" }));

    expect(mockPush).toHaveBeenCalledWith("/replay/12-test");
  });

  it("opens the replay for a trimmed ID typed into the input", () => {
    render(<ReplayViewerButton />);
    fireEvent.change(screen.getByRole("textbox", { name: "Replay ID" }), {
      target: { value: "  2-test " },
    });
    fireEvent.click(screen.getByRole("button", { name: "Open replay" }));

    expect(mockPush).toHaveBeenCalledWith("/replay/2-test");
  });

  it("disables the submit button while the input is blank", () => {
    render(<ReplayViewerButton />);
    const input = screen.getByRole("textbox", { name: "Replay ID" });
    const submit = screen.getByRole("button", { name: "Open replay" });

    expect(submit).toBeDisabled();
    fireEvent.change(input, { target: { value: "   " } });
    expect(submit).toBeDisabled();
    fireEvent.click(submit);
    expect(mockPush).not.toHaveBeenCalled();
  });
});
