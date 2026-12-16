// AI contribution: Under 50%
import type { RankedParticipant } from "@/shared/leaderboard";
import styles from "./Leaderboard.module.css";

// Lists ranked participants, showing each rank out of the total number of
// players, or an empty-state message when nobody is ranked yet.
export default function Leaderboard({
  participants,
}: {
  participants: readonly RankedParticipant[];
}) {
  if (participants.length === 0) {
    return <p className={styles.empty}>No participants are ranked yet.</p>;
  }

  const total = participants.length;
  const byRank = [...participants].sort((a, b) => a.rank - b.rank);

  return (
    <div className={styles.tableWrapper}>
      <table className={styles.table}>
        <caption>Leaderboard</caption>
        <thead>
          <tr>
            <th scope="col">Rank</th>
            <th scope="col">Participant</th>
            <th scope="col">Score</th>
          </tr>
        </thead>
        <tbody>
          {byRank.map((participant) => (
            <tr key={participant.participantId}>
              <td className={styles.rank}>
                {participant.rank} / {total}
              </td>
              <td>{participant.name}</td>
              <td>{participant.score}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
