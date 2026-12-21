#!/usr/bin/env node
import { createInterface } from "node:readline";

const url = process.env.MCP_UNITY_URL || "http://127.0.0.1:8090/mcp";
const token = process.env.MCP_UNITY_TOKEN || "";
const retries = Number(process.env.MCP_UNITY_RETRIES || 20);
const retryDelayMs = Number(process.env.MCP_UNITY_RETRY_DELAY_MS || 1500);

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const send = (message) => process.stdout.write(JSON.stringify(message) + "\n");

async function post(body) {
  const headers = { "Content-Type": "application/json", Accept: "application/json" };
  if (token) headers.Authorization = `Bearer ${token}`;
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

  try {
    const response = await post(line);
    const text = await response.text();
    if (response.status === 202 || text.length === 0) return;
    if (!response.ok && !text.startsWith("{")) throw new Error(`HTTP ${response.status}`);
    process.stdout.write(text.trim() + "\n");
  } catch (error) {
    if (request && request.id !== undefined && request.id !== null) {
      send({
        jsonrpc: "2.0",
        id: request.id,
        error: {
          code: -32000,
          message: `Cannot reach Unity at ${url}. Is the project open and the MCP Unity server running? (${error.message})`,
        },
      });
    }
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
