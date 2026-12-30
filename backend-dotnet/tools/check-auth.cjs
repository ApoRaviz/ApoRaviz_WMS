"use strict";

// From the repository root, with the isolated Compose API running:
// node --env-file=.local/foundation.env backend-dotnet/tools/check-auth.cjs
const assert = require("node:assert/strict");
const { randomBytes, scryptSync } = require("node:crypto");
const { readFile } = require("node:fs/promises");
const { resolve } = require("node:path");
const { Client } = require("../../backend/node_modules/pg");

const api = "http://127.0.0.1:5081/api";
const marker = "apo-wms-foundation/auth_preview/0.2-v1";
const migrations = ["001_module1.sql", "002_project_setup.sql", "003_internal_bigint_ids.sql"];
let stage = "local API readiness";

async function prepare(db) {
  stage = "isolated PostgreSQL 18 target";
  await db.connect();
  const { rows: [target] } = await db.query(`SELECT current_database() AS db, current_user AS actor,
    current_setting('server_version_num')::integer / 10000 AS major,
    pg_try_advisory_lock(5081, 55433) AS exclusive`);
  assert.deepEqual(target, { db: "apo_foundation_test", actor: "foundation", major: 18, exclusive: true });

  stage = "auth_preview ownership, marker and migrations";
  await db.query("BEGIN");
  try {
    const schema = await db.query("SELECT pg_get_userbyid(nspowner) AS owner FROM pg_namespace WHERE nspname='auth_preview'");
    if (!schema.rowCount) {
      await db.query("CREATE SCHEMA auth_preview");
      await db.query("SET LOCAL search_path TO auth_preview");
      await db.query("CREATE TABLE auth_preview_marker (purpose text PRIMARY KEY)");
      await db.query("INSERT INTO auth_preview_marker VALUES ($1)", [marker]);
      await db.query("CREATE TABLE schema_migrations (version integer PRIMARY KEY, applied_at timestamptz DEFAULT now() NOT NULL)");
      for (const [index, file] of migrations.entries()) {
        await db.query(await readFile(resolve(__dirname, "../../backend/migrations", file), "utf8"));
        await db.query("INSERT INTO schema_migrations(version) VALUES ($1)", [index + 1]);
      }
    } else {
      assert.equal(schema.rows[0].owner, "foundation");
    }
    const markers = await db.query("SELECT purpose FROM auth_preview.auth_preview_marker");
    assert.deepEqual(markers.rows, [{ purpose: marker }]);
    const versions = await db.query("SELECT version FROM auth_preview.schema_migrations ORDER BY version");
    assert.deepEqual(versions.rows.map(row => row.version), [1, 2, 3]);
    await db.query("COMMIT");
    console.log("OK  auth_preview " + (schema.rowCount ? "reused" : "created") + " on 55433 with migrations 001–003");
  } catch (error) {
    await db.query("ROLLBACK");
    throw error;
  }
}

// Independent Node check of the exact legacy encoding in backend/src/security.ts.
function encode(password, salt = randomBytes(16)) {
  assert.equal(salt.length, 16);
  const key = scryptSync(password, salt, 64, { N: 131072, r: 8, p: 1, maxmem: 256 * 1024 * 1024 });
  return ["scrypt", 131072, 8, 1, salt.toString("base64"), key.toString("base64")].join("$");
}

async function post(action, input, cookie, status, message) {
  const headers = { "Content-Type": "application/json", "X-WMS-Request": "1", Origin: "http://localhost:4200" };
  // Only replay the Production Secure cookie to this fixed loopback endpoint.
  if (cookie) headers.Cookie = cookie;
  const response = await fetch(api + "/auth/" + action, {
    method: "POST", headers, body: JSON.stringify(input), redirect: "error", signal: AbortSignal.timeout(20000),
  });
  const body = await response.json();
  assert.equal(response.status, status);
  const cookies = response.headers.getSetCookie();
  if (status !== 201) {
    assert.deepEqual(body, { statusCode: status, message });
    assert.equal(cookies.length, 0);
    return;
  }
  assert.equal(cookies.length, 1);
  const [session, ...attributes] = cookies[0].split(/;\s*/);
  assert.match(session, /^wms_session=[A-Za-z0-9_-]{43}$/);
  const flags = attributes.map(value => value.toLowerCase());
  for (const flag of ["httponly", "secure", "path=/", "samesite=lax", "max-age=28800"]) assert(flags.includes(flag));
  return { body, cookie: session };
}

async function check(db, id, username, password) {
  const newPassword = "ทดสอบ-" + randomBytes(24).toString("base64url");
  const login = { username: " " + username.toUpperCase() + " ", password };
  const change = { currentPassword: password, newPassword };
  const user = { id, username, name: "Preview operator", isAdmin: false, active: true, mustChangePassword: true };
  stage = "temporary login";
  const first = await post("login", login, null, 201);
  assert.deepEqual(first.body, { user, projects: [] });
  console.log("OK  201 temporary login, mustChangePassword=true, 8-hour Secure cookie");

  stage = "password validation";
  await post("password", { ...change, newPassword: password }, first.cookie, 400, "New password must be different");
  await post("password", { ...change, currentPassword: "wrong" }, first.cookie, 400, "Current password is incorrect");
  console.log("OK  400 duplicate password and incorrect current password");

  stage = "password change and session rotation";
  const changed = await post("password", change, first.cookie, 201);
  user.mustChangePassword = false;
  assert.deepEqual(changed.body, { user, projects: [] });
  assert.notEqual(first.cookie, changed.cookie);
  await post("password", change, first.cookie, 401, "Unauthorized");
  await post("login", login, null, 401, "Invalid username or password");
  console.log("OK  201 password changed, 401 for old cookie and temporary password");

  stage = "Node scrypt verification and new login";
  const { rows: [saved] } = await db.query("SELECT password_hash FROM auth_preview.users WHERE public_id=$1", [id]);
  assert.equal(encode(newPassword, Buffer.from(saved.password_hash.split("$")[4], "base64")), saved.password_hash);
  const next = await post("login", { username, password: newPassword }, null, 201);
  assert.deepEqual(next.body, { user, projects: [] });
  console.log("OK  Node verified .NET scrypt, 201 new login, mustChangePassword=false");
}

async function main() {
  const password = process.env.FOUNDATION_DB_PASSWORD;
  assert(password?.trim());
  const ready = await fetch(api + "/health/ready", { redirect: "error", signal: AbortSignal.timeout(6500) });
  assert.equal(ready.status, 200);
  assert.deepEqual(await ready.json(), { status: "ok" });
  stage = "0.2 API preflight before preparing data";
  await post("password", {}, null, 401, "Unauthorized");
  console.log("OK  ready on 5081, 401 for password change without a cookie");
  const db = new Client({
    host: "127.0.0.1", port: 55433, database: "apo_foundation_test", user: "foundation", password,
    options: "-c search_path=pg_catalog", ssl: false, connectionTimeoutMillis: 5000, statement_timeout: 10000,
  });
  db.on("error", () => { process.exitCode = 1; });
  try {
    await prepare(db);
    stage = "temporary non-admin setup";
    const username = "preview." + randomBytes(16).toString("hex");
    const temporary = randomBytes(24).toString("base64url");
    const { rows: [user] } = await db.query(`INSERT INTO auth_preview.users(username, name, password_hash, is_admin)
      VALUES ($1, 'Preview operator', $2, false) RETURNING public_id`, [username, encode(temporary)]);
    try {
      await db.query("SET default_transaction_read_only = on");
      await check(db, user.public_id, username, temporary);
    } finally {
      const lastStep = stage;
      stage = "temporary user cleanup";
      await db.query("SET default_transaction_read_only = off");
      const result = await db.query(`DELETE FROM auth_preview.users
        WHERE public_id=$1 AND username=$2 AND NOT is_admin`, [user.public_id, username]);
      assert.equal(result.rowCount, 1);
      console.log("OK  temporary user and sessions removed, auth_preview retained");
      stage = lastStep;
    }
  } finally {
    await db.end();
  }
}

main().catch(() => {
  // Never print HTTP bodies, cookie values, SQL parameters or assertion diffs.
  console.error("Auth check failed at " + stage);
  process.exitCode = 1;
});
