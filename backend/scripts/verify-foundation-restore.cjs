// Exercise a populated 002 -> dump -> restore -> 003 on synthetic data only.
const { execFileSync } = require("node:child_process");
const { randomBytes } = require("node:crypto");
const { readFileSync } = require("node:fs");
const { resolve, join } = require("node:path");
const assert = require("node:assert/strict");
const { Database } = require("../dist/db");
const { Client } = require("pg");

const password = process.env.FOUNDATION_DB_PASSWORD;
if (!password?.trim()) throw new Error("Missing foundation credentials");
const root = resolve(__dirname, "../..");
const name = "apo_foundation_test";
const restore = "foundation_restore_" + randomBytes(8).toString("hex");
const dump = join(root, ".local", restore + ".dump");
const url = (db) =>
  `postgresql://foundation:${encodeURIComponent(password)}@127.0.0.1:55433/${db}?sslmode=disable`;
process.env.TEST_DATABASE_URL = url(name);
const source = new Database({ testing: true });
const admin = new Client({
  connectionString: url(name),
  connectionTimeoutMillis: 4000,
});

function pgTool(tool, db, args) {
  const bin = process.env.FOUNDATION_PG_BIN;
  const env = Object.fromEntries(
    Object.entries(process.env).filter(([key]) => !/^PG/i.test(key)),
  );
  execFileSync(
    bin ? join(bin, tool) : tool,
    [
      "-w",
      "-h",
      "127.0.0.1",
      "-p",
      "55433",
      "-U",
      "foundation",
      "-d",
      db,
      ...args,
    ],
    {
      windowsHide: true,
      timeout: 30000,
      env: { ...env, PGPASSWORD: password, PGHOSTADDR: "127.0.0.1" },
    },
  );
}

async function drill() {
  let created = false;
  let target;
  try {
    await admin.connect();
    const check = await admin.query(
      "SELECT current_database() AS db, current_user AS actor, current_setting('server_version') AS version",
    );
    assert.equal(check.rows[0].db, name);
    assert.equal(check.rows[0].actor, "foundation");
    assert.match(check.rows[0].version, /^18\./);
    await source.query(`CREATE SCHEMA "${source.schema}"`);
    await source.query(
      "CREATE TABLE schema_migrations(version integer PRIMARY KEY)",
    );
    for (const file of ["001_module1.sql", "002_project_setup.sql"]) {
      await source.query(
        readFileSync(resolve(__dirname, "../migrations", file), "utf8"),
      );
    }
    await source.query(`INSERT INTO schema_migrations VALUES (1),(2);
      INSERT INTO users(id,username,name,password_hash) VALUES ('legacy-user','drill.user','Test user','fixture');
      INSERT INTO memberships VALUES ('legacy-user','apo','manager');
      INSERT INTO sessions(token_hash,user_id,expires_at) VALUES ('fixture','legacy-user',now()+interval '1 hour');
      INSERT INTO project_audit(project_id, actor_id, actor_name, section, after_value)
        VALUES ('apo','legacy-user','Test user','general','{"name":"Apo"}')`);
    pgTool("pg_dump", name, ["-Fc", "--schema", source.schema, "-f", dump]);
    await admin.query(`CREATE DATABASE "${restore}"`);
    created = true;
    pgTool("pg_restore", restore, [
      "--exit-on-error",
      "--no-owner",
      "--no-acl",
      dump,
    ]);
    Object.assign(process.env, {
      DATABASE_URL: url(restore),
      DATABASE_SCHEMA: source.schema,
      ADMIN_USERNAME: "drill.admin",
      ADMIN_PASSWORD: randomBytes(24).toString("hex"),
      ADMIN_NAME: "Temporary restore administrator",
    });
    target = new Database();
    const versions = async (db) =>
      (
        await db.query("SELECT version FROM schema_migrations ORDER BY version")
      ).rows.map((x) => x.version);
    assert.deepEqual(await versions(target), [1, 2]);
    await target.initialize();
    assert.deepEqual(await versions(target), [1, 2, 3]);
    const after =
      await target.query(`SELECT pg_typeof(u.id)::text AS kind, u.public_id AS member, p.public_id AS project,
          m.role_id AS role, a.after_value->>'name' AS name
        FROM users u JOIN memberships m ON m.user_id=u.id JOIN projects p ON p.id=m.project_id
        JOIN sessions s ON s.user_id=u.id JOIN project_audit a ON a.actor_id=u.id AND a.project_id=p.id
        WHERE s.token_hash='fixture'`);
    assert.deepEqual(after.rows, [
      {
        kind: "bigint",
        member: "legacy-user",
        project: "apo",
        role: "manager",
        name: "Apo",
      },
    ]);
    assert.deepEqual(await versions(source), [1, 2]);
    console.log(
      "Verified 002 -> dump -> isolated restore -> 003, bigint/public IDs, membership, session and audit.",
    );
    console.log("Synthetic backup retained under .local/" + restore + ".dump");
  } finally {
    if (target) await target.close();
    if (created) await admin.query(`DROP DATABASE "${restore}"`);
    await admin.end();
    await source.close();
  }
}

drill().catch((error) => {
  console.error(
    "Restore drill failed",
    error.code || error.name,
    error.stack?.split("\n").find((l) => l.includes("at drill")),
  );
  process.exitCode = 1;
});
