/* AI contribution: No substantial AI-generated content */
import styles from "./PastGamesList.module.css";

// Describes a past game by its ID, displayed date, and two participants.
export type PastGame = {
  id: string;
  datePlayed: string;
  participantOne: string;
  participantTwo: string;
};

// Displays past games and replay buttons, or an empty-state message.
// TODO: Implement proper redirection to replay viewer.
export default function PastGamesList({
  games,
}: {
  games: readonly PastGame[];
}) {
  if (games.length === 0) {
    return <p>No past games are available for replay.</p>;
  }

  return (
    <>
      <div className={styles.tableWrapper}>
        <table className={styles.table}>
          <caption>Past games</caption>
          <thead>
            <tr>
              <th scope="col">Date played</th>
              <th scope="col">Participants</th>
              <th scope="col">Replay</th>
            </tr>
          </thead>
          <tbody>
            {games.map((game) => (
              <tr key={game.id}>
                <td>{game.datePlayed}</td>
                <td>{game.participantOne} vs. {game.participantTwo}</td>
                <td>
                  <button className={styles.replayButton} type="button" disabled>
                    Replay
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}
