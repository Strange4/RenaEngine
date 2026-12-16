// AI contribution: No substantial AI-generated code
import type { NextConfig } from "next";
import dotenv from 'dotenv';
import dotenvExpand from 'dotenv-expand';

dotenv.config({ path: '../.env' });
dotenvExpand.expand(dotenv.config());

// Setting default environment variables
process.env.GAME_SERVER_URL = process.env.GAME_SERVER_URL || "http://localhost:5000"
process.env.ADMIN_TOKEN = process.env.ADMIN_TOKEN || "ADMIN-change-me"

const nextConfig: NextConfig = {
  output: "standalone",
  // better-sqlite3 is a native module; it must load from node_modules, not the bundle.
  serverExternalPackages: ["better-sqlite3"],
};

export default nextConfig;
