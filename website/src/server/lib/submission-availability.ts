// AI contribution: 50% or more AI-generated
import { getFeatureSetting } from "@/server/lib/game-server-settings";
import { SUBMISSIONS_PAUSED_FEATURE } from "@/shared/features";

export const SUBMISSIONS_PAUSED_MESSAGE =
  "Code submissions are temporarily paused by an administrator.";

export const SUBMISSIONS_UNAVAILABLE_MESSAGE =
  "Could not verify submission availability. Please try again later.";

export async function getSubmissionBlock() {
  const setting = await getFeatureSetting(SUBMISSIONS_PAUSED_FEATURE.key);
  if (!setting) return { message: SUBMISSIONS_UNAVAILABLE_MESSAGE, status: 503 };
  if (setting.enabled) return { message: SUBMISSIONS_PAUSED_MESSAGE, status: 403 };
  return null;
}
