import { existsSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const file = join(process.env.DATA_DIR!, "count.txt");

Bun.serve({
  port: Number(process.env.PORT),
  fetch(request) {
    const path = new URL(request.url).pathname;
    if (path === "/health") return new Response("ok");
    if (path !== "/") return new Response("Not found", { status: 404 });

    const count = existsSync(file) ? Number(readFileSync(file, "utf8")) : 0;
    if (request.method === "POST") {
      writeFileSync(file, String(count + 1));
      return Response.json({ count: count + 1 });
    }
    return Response.json({ count });
  },
});
