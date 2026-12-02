// AI contribution: No substantial AI-generated code
import Link from "next/link";
import { redirect } from "next/navigation";
import CodeUploadPanel from "@/app/components/CodeUploadPanel";
import AppTopBar from "@/app/components/AppTopBar";
import SdkDownloadPanel from "@/app/components/SdkDownloadPanel";
import { getFeatureAccess } from "@/server/lib/feature-access";
import { getSession } from "@/server/lib/session";
import { getSubmissionBlock } from "@/server/lib/submission-availability";
import { isFeatureAllowed, SDK_DOWNLOADS_FEATURE } from "@/shared/features";
import { isAdmin } from "@/shared/token";
import styles from "./participant.module.css";

export default async function ParticipantPage() {
  const session = await getSession();
  if (!session) redirect("/login");
  if (isAdmin(session)) redirect("/admin");
  const [sdkAccess, submissionBlock] = await Promise.all([
    getFeatureAccess(SDK_DOWNLOADS_FEATURE.key),
    getSubmissionBlock(),
  ]);
  const teamName = `Participant #${session.participantId}`;

  return (
    <main className={styles.page}>
      <AppTopBar label={teamName} />

      <div className={styles.content}>
        <section className={styles.welcome}>
          <h1 className={styles.welcomeTitle}>Welcome back, {teamName}</h1>
          <p className={styles.welcomeSub}>
            {/* GENERATED TEXT FOR PARTICIPANT WELCOME MESSAGE HERE */}
          </p>
        </section>

        <div className={styles.grid}>
          <section className={styles.card} aria-labelledby="sdk-title">
            <h2 className={styles.cardTitle} id="sdk-title">
              Starter SDK
            </h2>
            {isFeatureAllowed(sdkAccess) ? (
              <SdkDownloadPanel />
            ) : (
              <p className={styles.unavailable}>
                Starter SDK downloads are currently unavailable.
              </p>
            )}
          </section>

          <CodeUploadPanel
            key={submissionBlock?.status ?? "open"}
            disabledMessage={submissionBlock?.message}
          />

          <section className={styles.card} aria-labelledby="live-viewer-title">
            <h2 className={styles.cardTitle} id="live-viewer-title">
              Live Viewer
            </h2>
            <p className={styles.cardSub}>Watch your live game.</p>
            <Link
              className={styles.featureLink}
              href={`/live-viewer/${session.participantId}`}
            >
              Open live viewer
            </Link>
          </section>

          <section
            className={`${styles.card} ${styles.features}`}
            aria-labelledby="features-title"
          >
            <h2 className={styles.cardTitle} id="features-title">
              Features
            </h2>
            <p className={styles.cardSub}>
              {/* TODO - CHANGE THIS ONCE FEATURES ARE IMPLEMENTED */}
              Try out the temporary test feature.
            </p>
            <Link className={styles.featureLink} href="/test-feature">
              Open test feature
            </Link>
          </section>
        </div>
      </div>
    </main>
  );
}
