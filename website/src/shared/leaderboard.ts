// AI contribution: Under 50% 

// A participant and the score the leaderboard ranks them by.
export type LeaderboardParticipant = {
  participantId: string;
  name: string;
  score: number;
};

// A participant with their position on the leaderboard (1 = first place).
export type RankedParticipant = LeaderboardParticipant & {
  rank: number;
};

// Sorts participants by score, highest first, and gives each one a rank.
// Tied scores share a rank and the next rank is skipped (1, 2, 2, 4).
export function rankParticipants(
  participants: readonly LeaderboardParticipant[],
): RankedParticipant[] {
  const sorted = [...participants].sort((a, b) => b.score - a.score);

  const ranked: RankedParticipant[] = [];
  sorted.forEach((participant, index) => {
    const previous = ranked[index - 1];
    const rank =
      previous?.score === participant.score ? previous.rank : index + 1;
    ranked.push({ ...participant, rank });
  });
  return ranked;
}

// TODO: Replace with real scores once game results are tracked.
// Returns placeholder participants so the leaderboard can be shown.
export function getDummyLeaderboard(): RankedParticipant[] {
  return rankParticipants([
    { participantId: "1", name: "Participant #1", score: 12 },
    { participantId: "2", name: "Participant #2", score: 18 },
    { participantId: "3", name: "Participant #3", score: 7 },
    { participantId: "4", name: "Participant #4", score: 18 },
    { participantId: "5", name: "TestBot", score: 3 },
  ]);
}
