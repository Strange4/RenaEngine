// AI contribution: 50% or more AI-generated
import { createServer } from "node:http";

const features = new Map([
  ["/settings/features/test-feature", false],
  ["/settings/features/sdk-downloads", false],
  ["/settings/features/submissions-paused", false],
]);

createServer(async (request, response) => {
  if (!features.has(request.url)) {
    response.writeHead(404).end();
    return;
  }

  if (request.method === "PUT") {
    if (request.headers.authorization !== "Bearer ADMIN-playwright") {
      response.writeHead(403).end();
      return;
    }
    let body = "";
    for await (const chunk of request) body += chunk;
    try {
      const { enabled } = JSON.parse(body);
      if (typeof enabled !== "boolean") throw new Error("Missing setting");
      features.set(request.url, enabled);
    } catch {
      response.writeHead(400).end();
      return;
    }
  }

  response.writeHead(200, { "Content-Type": "application/json" });
  response.end(JSON.stringify({ enabled: features.get(request.url) }));
}).listen(5002, "127.0.0.1");
