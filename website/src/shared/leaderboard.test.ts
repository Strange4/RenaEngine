// AI contribution: 50% or more AI-generated
import { getDummyLeaderboard, rankParticipants } from "./leaderboard";

describe("rankParticipants", () => {
  it("ranks participants by score, highest first", () => {
    const ranked = rankParticipants([
      { participantId: "a", name: "Alpha", score: 5 },
      { participantId: "b", name: "Beta", score: 20 },
      { participantId: "c", name: "Gamma", score: 10 },
    ]);

    expect(ranked.map((p) => [p.name, p.rank])).toEqual([
      ["Beta", 1],
      ["Gamma", 2],
      ["Alpha", 3],
    ]);
  });

  it("gives tied scores the same rank and skips the next one", () => {
    const ranked = rankParticipants([
      { participantId: "a", name: "Alpha", score: 10 },
      { participantId: "b", name: "Beta", score: 10 },
      { participantId: "c", name: "Gamma", score: 30 },
      { participantId: "d", name: "Delta", score: 1 },
    ]);

    expect(ranked.map((p) => p.rank)).toEqual([1, 2, 2, 4]);
  });

  it("does not change the input array", () => {
    const participants = [
      { participantId: "a", name: "Alpha", score: 1 },
      { participantId: "b", name: "Beta", score: 2 },
    ];

    rankParticipants(participants);

    expect(participants.map((p) => p.name)).toEqual(["Alpha", "Beta"]);
  });

  it("returns an empty list when there are no participants", () => {
    expect(rankParticipants([])).toEqual([]);
  });
});

describe("getDummyLeaderboard", () => {
  it("returns ranked placeholder participants", () => {
    const leaderboard = getDummyLeaderboard();

    expect(leaderboard.length).toBeGreaterThan(0);
    expect(leaderboard[0].rank).toBe(1);
    for (let i = 1; i < leaderboard.length; i++) {
      expect(leaderboard[i].rank).toBeGreaterThanOrEqual(leaderboard[i - 1].rank);
    }
  });
});
