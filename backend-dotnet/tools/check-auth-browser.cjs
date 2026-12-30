"use strict";

// Run from the repository root after the Release, Angular and Nest builds:
// node --env-file=.local/foundation.env backend-dotnet/tools/check-auth-browser.cjs
const assert = require("node:assert/strict");
const { spawn } = require("node:child_process");
const { randomBytes } = require("node:crypto");
const { once } = require("node:events");
const { access, readFile } = require("node:fs/promises");
const http = require("node:http");
const { resolve } = require("node:path");
const { createInterface } = require("node:readline");
const express = require("../../backend/node_modules/express");
const { Client } = require("../../backend/node_modules/pg");
const { chromium } = require("../../frontend/node_modules/@playwright/test");
const { hashPassword, verifyPassword } = require("../../backend/dist/security.js");
const { parseCookie } = require("../../backend/dist/auth/auth.http.js");
const { AuthService } = require("../../backend/dist/auth/auth.service.js");
const { SessionsRepository } = require("../../backend/dist/auth/sessions.repository.js");
const { ProjectsService } = require("../../backend/dist/projects/projects.service.js");
const { ProjectsRepository } = require("../../backend/dist/projects/projects.repository.js");

const apiDir = resolve(__dirname, "../src/Wms.Api/bin/Release/net10.0");
const angular = resolve(__dirname, "../../frontend/dist/frontend/browser");
const schema = "auth_test_" + randomBytes(16).toString("hex");
const username = "browser.operator";
const temporary = randomBytes(24).toString("base64url");
const password = "ทดสอบ-" + randomBytes(24).toString("base64url");
let stage = "prerequisites";

async function prepare(db) {
  stage = "isolated PostgreSQL 18 preflight";
  await db.connect();
  const { rows } = await db.query(
    "SELECT current_database() AS db, current_user AS actor, current_setting('server_version_num') AS version",
  );
  assert.equal(rows[0].db, "apo_foundation_test");
  assert.equal(rows[0].actor, "foundation");
  assert.match(rows[0].version, /^18\d{4}$/);
  assert.match(schema, /^auth_test_[0-9a-f]{32}$/);

  stage = "temporary schema and operator fixture";
  await db.query("BEGIN");
  try {
    await db.query(`CREATE SCHEMA "${schema}"`);
    await db.query(`SET search_path TO "${schema}"`);
    for (const file of ["001_module1.sql", "002_project_setup.sql", "003_internal_bigint_ids.sql"]) {
      await db.query(await readFile(resolve(__dirname, "../../backend/migrations", file), "utf8"));
    }
    await db.query("INSERT INTO users(username, name, password_hash) VALUES ($1, 'Browser operator', $2)",
      [username, await hashPassword(temporary)]);
    await db.query(`INSERT INTO memberships(user_id, project_id, role_id)
      SELECT u.id, p.id, 'operator' FROM users u CROSS JOIN projects p
      WHERE u.username=$1 AND p.public_id='apo'`, [username]);
    await db.query("COMMIT");
  } catch (error) {
    await db.query("ROLLBACK");
    throw error;
  }
}

// Only GET /me uses compiled Nest services. Never invoke Database.initialize or start Nest.
function angularServer(db, api) {
  const app = express();
  const projects = new ProjectsService(new ProjectsRepository(db));
  const auth = new AuthService(undefined, undefined, new SessionsRepository(db), projects);
  app.get("/api/auth/me", async (req, res) => {
    try {
      const user = await auth.current(parseCookie(req), true);
      res.json(await auth.session(user));
    } catch (error) {
      if (error.getStatus?.() === 401) return res.status(401).json({ statusCode: 401, message: "Unauthorized" });
      res.sendStatus(500);
    }
  });
  app.post(["/api/auth/login", "/api/auth/password"], (req, res) => {
    if (!api.port) return res.sendStatus(503);
    const request = http.request({
      hostname: "127.0.0.1", port: api.port, method: "POST", path: req.path, headers: req.headers,
    }, (response) => {
      res.writeHead(response.statusCode, response.headers);
      response.pipe(res);
    });
    request.on("error", () => {
      if (!res.headersSent) res.sendStatus(502);
      else if (!res.writableEnded) res.destroy();
    });
    req.pipe(request);
  });
  app.use("/api", (_req, res) => res.sendStatus(404));
  app.use(express.static(angular));
  app.use((_req, res) => res.sendFile(resolve(angular, "index.html")));
  return app.listen(0, "127.0.0.1");
}

async function startApi(api, origin, secret) {
  stage = "Kestrel on a temporary loopback port";
  api.child = spawn("dotnet", ["Wms.Api.dll"], {
    cwd: apiDir, windowsHide: true, stdio: ["ignore", "pipe", "ignore"],
    env: {
      PATH: process.env.PATH, SystemRoot: process.env.SystemRoot, TEMP: process.env.TEMP,
      USERPROFILE: process.env.USERPROFILE, HOME: process.env.HOME,
      FOUNDATION_DB_PASSWORD: secret, Foundation__AuthSchema: schema,
      URLS: "http://127.0.0.1:0", APP_ORIGIN: origin, ASPNETCORE_ENVIRONMENT: "Development",
      "Logging__LogLevel__Microsoft.Hosting.Lifetime": "Information",
    },
  });
  await new Promise((ready, fail) => {
    const timer = setTimeout(fail, 30000);
    const lines = createInterface({ input: api.child.stdout });
    api.child.once("error", fail);
    api.child.once("close", () => { clearTimeout(timer); fail(); });
    lines.on("line", (line) => {
      const failure = line.match(/\b[A-Za-z.]+Exception\b/);
      if (failure) console.error("API exception type", failure[0]);
      const match = line.match(/Now listening on: http:\/\/127\.0\.0\.1:(\d+)/);
      if (match) {
        clearTimeout(timer);
        api.port = Number(match[1]);
        ready();
      }
    });
  });
}

async function checkAngular(page, origin) {
  page.setDefaultTimeout(15000);
  const input = (name) => page.getByLabel(name, { exact: true });
  const button = (name) => page.getByRole("button", { name, exact: true });
  async function submit(label, action, status) {
    const [response] = await Promise.all([
      page.waitForResponse(origin + "/api/auth/" + action),
      button(label).click(),
    ]);
    if (response.status() !== status) console.error(action, "HTTP", response.status(), "expected", status);
    assert.equal(response.status(), status);
    if (status !== 201) return;
    const session = await response.json();
    assert.equal(session.user.mustChangePassword, action === "login");
    assert.deepEqual(session.projects.map((project) => project.id), ["apo"]);
    stage = action + " redirect";
    await page.waitForURL(origin + (action === "login" ? "/password" : "/projects"));
    stage = action + " Nest restore";
    const restored = await page.request.get(origin + "/api/auth/me");
    assert.equal(restored.status(), 200);
    assert.deepEqual(await restored.json(), session);
  }

  stage = "invalid login and Thai error";
  await page.goto(origin + "/login");
  await input("ชื่อผู้ใช้").fill(username);
  await input("รหัสผ่าน").fill(password);
  await submit("เข้าสู่ระบบ", "login", 401);
  await page.getByRole("alert").filter({ hasText: "ชื่อผู้ใช้หรือรหัสผ่านไม่ถูกต้อง" }).waitFor();

  stage = "temporary login and forced password gate";
  await input("รหัสผ่าน").fill(temporary);
  await submit("เข้าสู่ระบบ", "login", 201);
  stage = "direct project navigation";
  const [original] = await page.context().cookies(origin);
  assert.equal(original.name, "wms_session");
  assert(original.httpOnly);
  await page.goto(origin + "/projects");
  await page.waitForURL(origin + "/password");

  stage = "password form errors";
  await input("รหัสผ่านปัจจุบัน").fill(password + "wrong");
  await input("รหัสผ่านใหม่").fill(password);
  await input("ยืนยันรหัสผ่านใหม่").fill(temporary);
  await button("เปลี่ยนรหัสผ่าน").click();
  await page.getByRole("alert").filter({ hasText: "รหัสผ่านใหม่ทั้งสองช่องไม่ตรงกัน" }).waitFor();
  await input("ยืนยันรหัสผ่านใหม่").fill(password);
  await submit("เปลี่ยนรหัสผ่าน", "password", 400);
  await page.getByRole("alert").filter({ hasText: "รหัสผ่านปัจจุบันไม่ถูกต้อง" }).waitFor();

  stage = "password change, session rotation and project list";
  await input("รหัสผ่านปัจจุบัน").fill(temporary);
  await submit("เปลี่ยนรหัสผ่าน", "password", 201);
  await button("เข้าโปรเจกต์ Apo").waitFor();
  const [rotated] = await page.context().cookies(origin);
  assert.equal(rotated.name, "wms_session");
  assert.notEqual(rotated.value, original.value);
  const oldSession = await fetch(origin + "/api/auth/me", {
    headers: { Cookie: "wms_session=" + original.value }, redirect: "error",
  });
  assert.equal(oldSession.status, 401);
}

async function main() {
  const secret = process.env.FOUNDATION_DB_PASSWORD;
  delete process.env.FOUNDATION_DB_PASSWORD; // Keep the database credential out of the browser environment.
  assert(secret?.trim());
  await access(resolve(apiDir, "Wms.Api.dll"));
  await access(resolve(angular, "index.html"));
  const db = new Client({
    host: "127.0.0.1", port: 55433, database: "apo_foundation_test", user: "foundation",
    password: secret, ssl: false, connectionTimeoutMillis: 5000, options: "-c search_path=pg_catalog",
  });
  const api = {};
  let ownsSchema = false;
  let browser, server;
  try {
    await prepare(db);
    ownsSchema = true;
    await db.query("SET default_transaction_read_only = on");
    server = angularServer(db, api);
    await once(server, "listening");
    const origin = "http://127.0.0.1:" + server.address().port;
    await startApi(api, origin, secret);
    stage = "Playwright Edge";
    browser = await chromium.launch({ channel: "msedge", headless: true });
    const page = await browser.newPage();
    await page.route("**/*", (route) =>
      route.request().url().startsWith(origin + "/") ? route.continue() : route.abort());
    await checkAngular(page, origin);

    stage = "legacy verification of the .NET password";
    const { rows } = await db.query("SELECT password_hash FROM users WHERE username = $1", [username]);
    assert(await verifyPassword(password, rows[0].password_hash));
    assert.equal(await verifyPassword(temporary, rows[0].password_hash), false);
    stage = "cleanup";
  } finally {
    try {
      await browser?.close();
    } finally {
      server?.close();
      server?.closeAllConnections();
      api.child?.kill();
      try {
        if (ownsSchema) {
          await db.query("SET default_transaction_read_only = off");
          await db.query(`DROP SCHEMA "${schema}" CASCADE`);
        }
      } finally {
        await db.end();
      }
    }
  }
  console.log("Edge passed: .NET login/password, Thai errors, password gate, Nest session and password compatibility.");
}

main().catch(() => {
  // Browser and driver diagnostics can contain passwords, cookies or SQL values.
  console.error("Auth browser check failed at " + stage);
  process.exitCode = 1;
});
