import { expect, test } from "vitest";
import { Database } from "../src/db";
import { SetupRepository } from "../src/projects/setup/setup.repository";

test("history returns the newest audit first across a change in ID width", async () => {
  const db = new Database({ testing: true });
  try {
    await db.initialize();
    const history = await db.transaction(async (client) => {
      await client.query(
        `INSERT INTO project_audit (project_id, actor_id, actor_name, section, after_value)
         SELECT p.id, u.id, u.name, 'general', jsonb_build_object('revision', n)
         FROM projects p CROSS JOIN users u CROSS JOIN generate_series(1,12) n
         WHERE p.public_id = $1 AND u.username = $2 ORDER BY n`,
        ["apo", process.env.ADMIN_USERNAME],
      );
      return new SetupRepository().history("apo", client);
    });
    expect(history.map((item) => item.id)).toEqual(
      Array.from({ length: 12 }, (_, index) => String(12 - index)),
    );
  } finally {
    await db.close();
  }
});
