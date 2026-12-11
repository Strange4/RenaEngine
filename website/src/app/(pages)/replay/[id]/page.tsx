// AI contribution: No substantial AI-generated code
import ReplayLoader from "@/app/components/ReplayLoader";

export default async function ReplayPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;

  return (
    <div className="live-viewer live-viewer-page">
      <header className="scoreboard">
        <h1>Scoreboard</h1>
        <span>Game #{id}</span>
      </header>
      <ReplayLoader gameId={id} />
    </div>
  );
}
