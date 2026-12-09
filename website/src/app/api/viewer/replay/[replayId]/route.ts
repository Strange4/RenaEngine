// AI contribution: No substantial AI-generated code
import { GET as getReplay } from "@/server/routes/viewer/replay";
import { NextRequest } from "next/server";

export async function GET(
  request: NextRequest,
  { params }: { params: Promise<{ replayId: string }> },
) {
  const { replayId } = await params;
  return getReplay(request, replayId);
}
