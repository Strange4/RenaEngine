// AI contribution: No substantial AI-generated code
import { cookies, headers } from "next/headers";
import { parseToken, type ParsedToken } from "@/shared/token";

export const SESSION_COOKIE = "session_token";
const SESSION_MAX_AGE_SECONDS = 60 * 60 * 24;

export const sessionCookieOptions = {
  httpOnly: true,
  sameSite: "strict",
  secure: process.env.NODE_ENV === "production",
  path: "/",
  maxAge: SESSION_MAX_AGE_SECONDS,
} as const;

export type Session = ParsedToken & { token: string };

export async function getSession(): Promise<Session | null> {
  const token = (await cookies()).get(SESSION_COOKIE)?.value;
  if (!token) return null;
  const parsed = parseToken(token);
  return parsed ? { ...parsed, token } : null;
}

export async function getBearerToken(): Promise<Session | null> {
  const headerList = await headers();
  const bearerToken = headerList.get("authorization");
  if (!bearerToken || !bearerToken.startsWith("Bearer ")) {
    return null;
  }
  const token = bearerToken.slice("Bearer ".length);
  const parsed = parseToken(token);
  return parsed ? { ...parsed, token } : null;
}
