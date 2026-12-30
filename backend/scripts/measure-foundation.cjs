// @ts-check
"use strict";

// Build the legacy backend first. Run with Node 24 and FOUNDATION_DB_PASSWORD
// only. Never start the regular backend or load its development env file.
const assert = require("node:assert/strict");
const { randomBytes } = require("node:crypto");
const { Client } = require("pg");
const request = require("supertest");

const warmup = 3;
const iterations = 30;
const origin = "http://127.0.0.1:4200";
const writes = { Origin: origin, "X-WMS-Request": "1" };
const setup = "/api/projects/apo/setup";
const username = "foundation." + randomBytes(6).toString("hex");
const initialPassword = randomBytes(24).toString("base64url");
const password = randomBytes(24).toString("base64url");
let stage = "configuration (set FOUNDATION_DB_PASSWORD)";

async function prepareTestDatabase() {
  const secret = process.env.FOUNDATION_DB_PASSWORD;
  if (!secret?.trim()) throw new Error("Missing test password");
  // Database({testing:true}) otherwise falls back to DATABASE_URL.
  delete process.env.DATABASE_URL;
  delete process.env.DATABASE_SCHEMA;
  const connectionString = `postgresql://foundation:${encodeURIComponent(secret)}@127.0.0.1:55433/apo_foundation_test?sslmode=disable`;
  Object.assign(process.env, {
    NODE_ENV: "test",
    TEST_DATABASE_URL: connectionString,
    ADMIN_USERNAME: username,
    ADMIN_PASSWORD: initialPassword,
    ADMIN_NAME: "Foundation fixture",
    APP_ORIGIN: origin,
  });

  stage = "preflight of local apo_foundation_test on 55433";
  const client = new Client({
    connectionString,
    connectionTimeoutMillis: 5000,
  });
  try {
    await client.connect();
    const { rows } = await client.query(
      "SELECT current_database() AS db, current_user AS actor, current_setting('server_version') AS version",
    );
    assert.equal(rows[0].db, "apo_foundation_test");
    assert.equal(rows[0].actor, "foundation");
    assert.match(rows[0].version, /^18\./);
    return rows[0].version;
  } finally {
    await client.end();
  }
}

/** @param {number[]} samples */
function summary(samples) {
  const sorted = samples.toSorted((a, b) => a - b);
  const count = sorted.length;
  // Nearest-rank percentiles of successful requests, including body transfer.
  /** @param {number} fraction */
  const percentile = (fraction) =>
    count ? Number(sorted[Math.ceil(count * fraction) - 1].toFixed(2)) : null;
  return { successes: count, p50Ms: percentile(0.5), p95Ms: percentile(0.95) };
}

/** @param {request.Response} response */
function sessionCookie(response) {
  const cookie = response.headers["set-cookie"]?.[0]?.split(";")[0];
  assert.match(cookie, /^wms_session=.+$/);
  return cookie;
}

/** @param {unknown} projects */
function checkProjects(projects) {
  assert(Array.isArray(projects));
  assert.deepEqual(projects.map((project) => project.id).sort(), [
    "apo",
    "mdr",
    "squ",
  ]);
}

/** @param {import("node:http").Server} server */
async function measure(server) {
  const http = request(server);
  /** @param {string} value */
  const login = (value) =>
    http
      .post("/api/auth/login")
      .set(writes)
      .send({ username, password: value });

  // Exercise the actual initial password gate outside the timed workload.
  stage = "fixture login and password change";
  const initial = await login(initialPassword).timeout(15000).expect(201);
  await http
    .post("/api/auth/password")
    .set(writes)
    .set("Cookie", sessionCookie(initial))
    .send({ currentPassword: initialPassword, newPassword: password })
    .timeout(15000)
    .expect(201);

  /** @type {Map<string, {ms: number[], errors: number}>} */
  const timings = new Map();
  for (let i = 0; i < warmup + iterations; i++) {
    const measured = i >= warmup;
    /**
     * @param {string} route
     * @param {request.Test} call
     * @param {(response: request.Response) => void} validate
     */
    async function time(route, call, validate) {
      stage = route;
      const stats = timings.get(route) ?? { ms: [], errors: 0 };
      timings.set(route, stats);
      try {
        const start = performance.now();
        const result = await call.timeout(15000);
        const elapsed = performance.now() - start;
        validate(result);
        if (measured) stats.ms.push(elapsed);
        return result;
      } catch (error) {
        if (measured) stats.errors++;
        throw error;
      }
    }

    try {
      const result = await time(
        "POST /api/auth/login",
        login(password).expect(201),
        (r) => {
          sessionCookie(r);
          assert.equal(r.body.user.username, username);
          assert.equal(r.body.user.mustChangePassword, false);
          checkProjects(r.body.projects);
        },
      );
      const cookie = sessionCookie(result);
      for (const path of ["/api/admin/projects", "/api/admin/project-setup"]) {
        await time(
          "GET " + path,
          http.get(path).set("Cookie", cookie).expect(200),
          (r) => checkProjects(r.body),
        );
      }
      const detail = await time(
        "GET " + setup,
        http.get(setup).set("Cookie", cookie).expect(200),
        (r) => {
          assert.equal(r.body.project.id, "apo");
          assert(Number.isSafeInteger(r.body.project.version));
        },
      );
      const version = detail.body.project.version;
      const name = "Foundation sample " + i;
      await time(
        "PATCH " + setup + "/general",
        http
          .patch(setup + "/general")
          .set(writes)
          .set("Cookie", cookie)
          .send({ version, name, description: "", accent: "blue" })
          .expect(200),
        (r) => {
          assert.equal(r.body.project.id, "apo");
          assert.equal(r.body.project.name, name);
          assert.equal(r.body.project.version, version + 1);
          assert.equal(r.body.history[0].after.name, name);
        },
      );
    } catch (error) {
      if (!measured) throw error;
      // Skip the rest of a failed workflow. Never reuse stale cookies or versions.
      process.exitCode = 1;
    }
  }
  return Array.from(timings, ([route, { ms, errors }]) => ({
    route,
    ...summary(ms),
    errors,
    skipped: iterations - ms.length - errors,
  }));
}

async function main() {
  const postgres = await prepareTestDatabase();
  stage = "legacy build and isolated schema initialization";
  const { createApp } = require("../dist/app.js");
  const app = await createApp({ testing: true });
  let results;
  try {
    app.useLogger(false);
    stage = "loopback listener";
    const server = await app.listen(0, "127.0.0.1");
    results = await measure(server);
  } finally {
    // The legacy test harness drops only the random schema it owns.
    await app.close();
  }
  console.log(
    JSON.stringify(
      {
        backend: "NestJS",
        node: process.version,
        postgres,
        fixture: "1 admin, 3 seeded projects, one additional audit per save",
        concurrency: 1,
        warmup,
        iterations,
        results,
      },
      null,
      2,
    ),
  );
}

main().catch(() => {
  // Never print driver details, response bodies, passwords, or session cookies.
  console.error("Foundation measurement failed at " + stage);
  process.exitCode = 1;
});
