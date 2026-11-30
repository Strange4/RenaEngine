import { act, fireEvent, render, screen } from "@testing-library/react";
import GuidedTutorial, { type TutorialStep } from "./GuidedTutorial";

const STEPS: TutorialStep[] = [
  { targets: ["first", "second"], text: "Step one text" },
  { targets: ["third"], text: "Step two text" },
  { targets: ["not-on-the-page"], text: "Step three text" },
];

// jsdom doesn't lay out the page, so every element measures 0×0 at (0, 0).
// This gives each target a made-up position instead
function placeTarget(name: string, left: number, top: number) {
  const element = document.querySelector(`[data-tutorial="${name}"]`) as HTMLElement;
  // jsdom has no DOMRect class, so a plain object with the same fields stands in for it
  const rect = { left, top, width: 40, height: 20, right: left + 40, bottom: top + 20, x: left, y: top };
  element.getBoundingClientRect = () => ({ ...rect, toJSON: () => rect });
}

function renderTutorial() {
  const result = render(
    <>
      <button data-tutorial="first">A</button>
      <button data-tutorial="second">B</button>
      <button data-tutorial="third">C</button>
      <GuidedTutorial title="Tutorial" description="How to use the controls" steps={STEPS} />
    </>,
  );
  placeTarget("first", 100, 500);
  placeTarget("second", 200, 500);
  placeTarget("third", 300, 100);
  return result;
}

const button = (name: string) => screen.getByRole("button", { name });
const highlights = () => screen.queryAllByTestId("highlight");

describe("GuidedTutorial", () => {
  it("opens on the intro screen", () => {
    renderTutorial();

    expect(screen.getByRole("dialog", { name: "Tutorial" })).toHaveTextContent("How to use the controls");
    expect(button("Start tutorial")).toBeInTheDocument();
    expect(highlights()).toHaveLength(0);
  });

  it("opens again every time the page is visited", () => {
    const { unmount } = renderTutorial();
    fireEvent.click(button("Skip tutorial"));
    unmount();

    renderTutorial();

    expect(screen.getByRole("dialog", { name: "Tutorial" })).toBeInTheDocument();
  });

  it("skipping closes the tutorial", () => {
    renderTutorial();

    fireEvent.click(button("Skip tutorial"));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });


  it("highlights every target of a step, around the target", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));

    expect(screen.getByText("Step one text")).toBeInTheDocument();
    expect(screen.getByText("1 / 3")).toBeInTheDocument();
    expect(highlights()).toHaveLength(2);
    // 6px of padding on every side of the 40×20 target at (100, 500)
    expect(highlights()[0]).toHaveStyle({ left: "94px", top: "494px", width: "52px", height: "32px" });
  });

  it("puts the card above low targets and below high ones", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));
    // jsdom's window is 768px high; the targets' top is at 500 - 6 = 494
    expect(screen.getByRole("dialog")).toHaveStyle({ bottom: `${768 - 494 + 12}px` });

    fireEvent.click(button("Next"));
    // the target's bottom is at 100 + 20 + 6 = 126
    expect(screen.getByRole("dialog")).toHaveStyle({ top: `${126 + 12}px` });
  });

  it("goes forward and back through the steps", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));

    expect(button("Back")).toBeDisabled();
    expect(button("Next")).toHaveFocus();

    fireEvent.click(button("Next"));
    expect(screen.getByText("Step two text")).toBeInTheDocument();
    expect(screen.getByText("2 / 3")).toBeInTheDocument();
    expect(highlights()).toHaveLength(1);

    fireEvent.click(button("Back"));
    expect(screen.getByText("Step one text")).toBeInTheDocument();
  });

  it("centers the card when a step's target isn't on the page", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));
    fireEvent.click(button("Next"));
    fireEvent.click(button("Next"));

    expect(screen.getByText("Step three text")).toBeInTheDocument();
    expect(highlights()).toHaveLength(0);
    // jsdom's window is 1024px wide: (1024 - 440) / 2
    expect(screen.getByRole("dialog")).toHaveStyle({ left: "292px", width: "440px" });
  });

  it("finishes with Done on the last step", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));
    fireEvent.click(button("Next"));
    fireEvent.click(button("Next"));

    fireEvent.click(button("Done"));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("closes with the × button", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));

    fireEvent.click(button("Close"));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("closes with Escape", () => {
    renderTutorial();

    fireEvent.keyDown(document, { key: "Escape" });

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("follows the targets when the window is resized", () => {
    renderTutorial();
    fireEvent.click(button("Start tutorial"));

    placeTarget("first", 150, 400);
    act(() => {
      window.dispatchEvent(new Event("resize"));
    });

    expect(highlights()[0]).toHaveStyle({ left: "144px", top: "394px" });
  });

});