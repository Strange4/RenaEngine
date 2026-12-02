/* AI contribution: 50% or more AI-generated */
import { render, screen, within } from "@testing-library/react";
import PastGamesList from "./PastGamesList";

describe("PastGamesList", () => {
  it("lists each game's date and participants with an unavailable replay button", () => {
    render(
      <PastGamesList
        games={[
          { id: "1", datePlayed: "2026-11-30", participantOne: "Alpha", participantTwo: "Beta" },
          { id: "2", datePlayed: "2026-12-01", participantOne: "Gamma", participantTwo: "Delta" },
        ]}
      />,
    );

    const table = screen.getByRole("table", { name: "Past games" });
    expect(within(table).getAllByRole("columnheader").map((header) => header.textContent)).toEqual([
      "Date played",
      "Participants",
      "Replay",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows).toHaveLength(2);
    expect(rows[0]).toHaveTextContent("2026-11-30");
    expect(rows[0]).toHaveTextContent("Alpha vs. Beta");
    expect(rows[1]).toHaveTextContent("2026-12-01");
    expect(rows[1]).toHaveTextContent("Gamma vs. Delta");
    for (const row of rows) {
      expect(within(row).getByRole("button", { name: "Replay" })).toBeDisabled();
    }
    expect(screen.getByText("Replay viewing is not available yet.")).toBeInTheDocument();
  });

  it("shows an empty state when there are no games", () => {
    render(<PastGamesList games={[]} />);

    expect(screen.getByText("No past games are available for replay.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });
});
