#!/usr/bin/env node
import { createInterface } from "node:readline";

const url = process.env.RAVENLINK_URL || "http://127.0.0.1:8090/mcp";
const token = process.env.RAVENLINK_TOKEN || "";
const retries = Number(process.env.RAVENLINK_RETRIES || 20);
const retryDelayMs = Number(process.env.RAVENLINK_RETRY_DELAY_MS || 1500);

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const send = (message) => process.stdout.write(JSON.stringify(message) + "\n");
let session = "";
let client = "";

async function post(body) {
  const headers = { "Content-Type": "application/json", Accept: "application/json" };
  headers["User-Agent"] = `ravenlink-bridge ${client}`.trim();
  if (token) headers.Authorization = `Bearer ${token}`;
  if (session) headers["Mcp-Session-Id"] = session;
  let lastError;
  for (let attempt = 0; attempt <= retries; attempt++) {
    try {
      return await fetch(url, { method: "POST", headers, body });
    } catch (error) {
      lastError = error;
      await sleep(retryDelayMs);
    }
  }
  throw lastError;
}

async function forward(line) {
  let request;
  try {
    request = JSON.parse(line);
  } catch {
    send({ jsonrpc: "2.0", id: null, error: { code: -32700, message: "Parse error" } });
    return;
  }

  const fail = (message) => {
    if (request && request.id !== undefined && request.id !== null) {
      send({ jsonrpc: "2.0", id: request.id, error: { code: -32000, message } });
    }
  };

  if (request?.method === "initialize") {
    client = String(request.params?.clientInfo?.name ?? "").replace(/[^\x20-\x7e]/g, "");
  }

  try {
    const response = await post(line);
    session = response.headers.get("mcp-session-id") ?? session;
    const text = await response.text();
    if (response.ok) {
      if (response.status !== 202 && text.length > 0) process.stdout.write(text.trim() + "\n");
      return;
    }
    fail(`Unity refused the request (HTTP ${response.status}): ${reason(text)}`);
  } catch (error) {
    fail(
      `Unity is not reachable at ${url}. Open the project in the Unity Editor and start the server (Tools > RavenLink). ` +
        `It also restarts while scripts compile: try again in a moment. (${error.cause?.code || error.message})`,
    );
  }
}

function reason(text) {
  const raw = text.slice(0, 200) || "no explanation";
  try {
    const { error } = JSON.parse(text);
    return (typeof error === "string" ? error : error?.message) || raw;
  } catch {
    return raw;
  }
}

const rl = createInterface({ input: process.stdin });
const pending = new Set();
rl.on("line", (line) => {
  if (!line.trim()) return;
  const job = forward(line).finally(() => pending.delete(job));
  pending.add(job);
});
rl.on("close", async () => {
  await Promise.all(pending);
  process.exit(0);
});
