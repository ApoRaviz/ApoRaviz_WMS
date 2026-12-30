// Static comparison only. Importing the app would risk initializing a database.
const assert = require("node:assert/strict");
const { globSync, readFileSync } = require("node:fs");
const { resolve } = require("node:path");
const ts = require("typescript");

const src = resolve(__dirname, "../src");
const baseline = resolve(__dirname, "../../docs/qa/0.1-api-contracts.md");
const verbs = new Set([
  "Get",
  "Post",
  "Patch",
  "Put",
  "Delete",
  "All",
  "Head",
  "Options",
]);

function parse(file) {
  const text = readFileSync(resolve(src, file), "utf8");
  return ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true);
}

function decorators(node) {
  return (ts.getDecorators(node) ?? [])
    .map((decorator) => decorator.expression)
    .filter(ts.isCallExpression);
}

function routePart(call) {
  const [arg] = call.arguments;
  if (!arg) return "";
  assert(
    ts.isStringLiteralLike(arg),
    `Expected literal path in ${call.getText()}`,
  );
  return arg.text;
}

function globalPrefix() {
  const prefixes = [];
  function visit(node) {
    if (
      ts.isCallExpression(node) &&
      ts.isPropertyAccessExpression(node.expression) &&
      node.expression.name.text === "setGlobalPrefix"
    ) {
      prefixes.push(routePart(node));
    }
    ts.forEachChild(node, visit);
  }
  visit(parse("app.ts"));
  assert.equal(prefixes.length, 1, "Expected one global API prefix in app.ts");
  return prefixes[0];
}

function guards(calls) {
  return (
    calls
      .flatMap((call) => {
        switch (call.expression.getText()) {
          case "UseGuards":
            return call.arguments.map((guard) =>
              guard.getText().replace(/Guard$/, ""),
            );
          case "AllowPasswordGate":
            return ["AllowPasswordGate"];
          default:
            return [];
        }
      })
      .join(", ") || "—"
  );
}

function readControllers() {
  const routes = new Map();
  const prefix = globalPrefix();
  for (const file of globSync("**/*.ts", { cwd: src })) {
    for (const cls of parse(file).statements.filter(ts.isClassDeclaration)) {
      const shared = decorators(cls);
      const controller = shared.find(
        (call) => call.expression.getText() === "Controller",
      );
      if (!controller) continue;
      for (const method of cls.members.filter(ts.isMethodDeclaration)) {
        const calls = decorators(method);
        const httpCode = calls.find(
          (call) => call.expression.getText() === "HttpCode",
        );
        for (const call of calls.filter((c) =>
          verbs.has(c.expression.getText()),
        )) {
          const verb = call.expression.getText().toUpperCase();
          const path = [prefix, routePart(controller), routePart(call)]
            .filter(Boolean)
            .join("/");
          const key = `${verb} /${path}`;
          const status =
            httpCode?.arguments[0]?.getText() ??
            (verb === "POST" ? "201" : "200");
          assert(!routes.has(key), `Duplicate controller route: ${key}`);
          routes.set(key, { status, guards: guards([...shared, ...calls]) });
        }
      }
    }
  }
  return routes;
}

function readTable() {
  const routes = new Map();
  for (const line of readFileSync(baseline, "utf8").split(/\r?\n/)) {
    if (!line.startsWith("| `")) continue;
    const [, route, status, guards] = line.split("|").map((s) => s.trim());
    assert.match(route, /^`[A-Z]+ \/[^\s`]+`$/, `Invalid route: ${line}`);
    const key = route.slice(1, -1);
    assert(!routes.has(key), `Duplicate documented route: ${key}`);
    routes.set(key, { status, guards });
  }
  return routes;
}

const documented = readTable();
const actual = readControllers();
assert.equal(documented.size, 24, "dade7f7 has 24 baseline endpoints");
assert.deepEqual(actual, documented);
console.log(
  `Verified ${actual.size} legacy endpoints: method, path, success status and guard decorators.`,
);
