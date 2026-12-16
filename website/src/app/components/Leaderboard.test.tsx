// AI contribution: 50% or more AI-generated
import { render, screen, within } from "@testing-library/react";
import Leaderboard from "./Leaderboard";

describe("Leaderboard", () => {
  it("lists each participant in rank order with their rank out of the total", () => {
    render(
      <Leaderboard
        participants={[
          { participantId: "2", name: "Beta", score: 10, rank: 2 },
          { participantId: "1", name: "Alpha", score: 20, rank: 1 },
          { participantId: "3", name: "Gamma", score: 5, rank: 3 },
        ]}
      />,
    );

    const table = screen.getByRole("table", { name: "Leaderboard" });
    expect(
      within(table).getAllByRole("columnheader").map((header) => header.textContent),
    ).toEqual(["Rank", "Participant", "Score"]);

    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows.map((row) => row.textContent)).toEqual([
      "1 / 3Alpha20",
      "2 / 3Beta10",
      "3 / 3Gamma5",
    ]);
  });

  it("shows tied participants with the same rank", () => {
    render(
      <Leaderboard
        participants={[
          { participantId: "1", name: "Alpha", score: 10, rank: 1 },
          { participantId: "2", name: "Beta", score: 10, rank: 1 },
        ]}
      />,
    );

    const rows = screen.getAllByRole("row").slice(1);
    expect(within(rows[0]).getByText("1 / 2")).toBeInTheDocument();
    expect(within(rows[1]).getByText("1 / 2")).toBeInTheDocument();
  });

  it("shows an empty state when there are no participants", () => {
    render(<Leaderboard participants={[]} />);

    expect(screen.getByText("No participants are ranked yet.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });
});
