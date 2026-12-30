// Run the original suite without ever loading the development .env.
const { randomBytes } = require("node:crypto");
const { spawnSync } = require("node:child_process");
const { resolve } = require("node:path");

const secret = process.env.FOUNDATION_DB_PASSWORD;
if (!secret?.trim()) throw new Error("Missing isolated database credentials");
const url = `postgresql://foundation:${encodeURIComponent(secret)}@127.0.0.1:55433/apo_foundation_test?sslmode=disable`;
const result = spawnSync(
  process.execPath,
  ["node_modules/vitest/vitest.mjs", "run", ...process.argv.slice(2)],
  {
    cwd: resolve(__dirname, ".."),
    stdio: "inherit",
    env: {
      ...process.env,
      NODE_ENV: "test",
      TEST_DATABASE_URL: url,
      DATABASE_URL: url,
      DATABASE_SCHEMA: "test_foundation_" + randomBytes(8).toString("hex"),
      APP_ORIGIN: "http://localhost:4200",
      ADMIN_USERNAME: "foundation.admin",
      ADMIN_NAME: "Foundation test administrator",
      ADMIN_PASSWORD: randomBytes(24).toString("base64url"),
    },
  },
);
process.exitCode = result.status ?? 1;
