import assert from "node:assert/strict";
import test from "node:test";
import { consume, publish } from "./dist/ci/publish.js";

const head = "b".repeat(40);
const base = { ref: "main", sha: "a".repeat(40) };
const context = {
  repository: "owner/repo", runId: "123", attempt: "1",
  event: { action: "opened", number: 42, pull_request: { base, head: { sha: head } } },
};
const retry = { ...context, event: { ...context.event, action: "labeled", label: { name: "ai-cr:review" } } };
const bot = { login: "github-actions[bot]", type: "Bot" };

function reviewed(score = 7) {
  const grade = value => ({ score: value, rationale: "Evidence." });
  return { status: "reviewed", head, review: {
    summary: "Adds division.", passed: score >= 7,
    scores: { correctness: grade(score), security: grade(9), readability: grade(9), testAdequacy: grade(9) },
    findings: [{ file: "a.cs", line: 12, severity: "high", message: "Handle zero." }],
  } };
}

function fixture(...initial) {
  const labels = new Set(["keep", ...initial]);
  const comments = [];
  const pr = { state: "open", base, head: { sha: head } };
  const request = async (method, path, payload) => {
    if (method === "GET" && path === "/pulls/42") {
      return { ...pr, labels: [...labels].map(name => ({ name })) };
    }
    if (method === "GET" && path.startsWith("/issues/42/comments?per_page=100&page=")) {
      const start = (Number(path.split("=").at(-1)) - 1) * 100;
      return comments.slice(start, start + 100);
    }
    if (method === "DELETE" && path.startsWith("/issues/42/labels/")) {
      assert.ok(labels.delete(decodeURIComponent(path.split("/").at(-1))));
      return;
    }
    if (method === "POST" && path === "/issues/42/comments") {
      comments.push({ user: bot, body: payload.body });
      return;
    }
    if (method === "POST" && path === "/issues/42/labels") {
      assert.ok(comments.length, "comment must precede verdict");
      for (const name of payload.labels) labels.add(name);
      return;
    }
    assert.fail(method + " " + path);
  };
  return { pr, labels, comments, request };
}

test("retry consumes the command, preserves unrelated labels and appends a new verdict", async () => {
  const { labels, comments, request } = fixture("ai-cr:failed");
  assert.equal(await consume(context, request), true);
  await publish(context, reviewed(), request);
  assert.deepEqual([...labels], ["keep", "ai-cr:passed"]);
  labels.add("ai-cr:review");
  const next = { ...retry, attempt: "2" };
  assert.equal(await consume(next, request), true);
  assert.deepEqual([...labels], ["keep"]);
  const report = reviewed(6);
  report.review.passed = true; // Untrusted transport must not override score calculation.
  await publish(next, report, request);
  assert.equal(comments.length, 2);
  assert.match(comments[0].body, /Passed/);
  assert.match(comments[1].body, /Failed/);
  for (const value of [head, "actions/runs/123/attempts/2", "correctness: 6/10", "Evidence.", "a.cs:12", "Handle zero."]) {
    assert.ok(comments[1].body.includes(value));
  }
  assert.deepEqual([...labels], ["keep", "ai-cr:failed"]);
});

test("replayed HTTP calls recognize a bot marker on a later page, not copied user text", async () => {
  const { comments, labels, request } = fixture();
  comments.push(...Array(100).fill({ user: { login: "visitor", type: "User" }, body: "<!-- ai-cr:123:1 -->\n" }));
  await assert.rejects(publish(context, reviewed(), async (...args) => {
    const response = await request(...args);
    if (args[0] === "POST") throw new Error("Lost response");
    return response;
  }), /Lost response/);
  assert.deepEqual([...labels], ["keep"]);
  await publish(context, reviewed(), request);
  assert.equal(comments.length, 101);
  assert.deepEqual([...labels], ["keep", "ai-cr:passed"]);
});

test("synchronize only clears verdicts; unrelated label events do nothing", async () => {
  const { labels, comments, request } = fixture("ai-cr:passed", "ai-cr:failed");
  const other = { ...context, event: { ...retry.event, label: { name: "keep" } } };
  assert.equal(await consume(other, request), false);
  assert.equal(labels.size, 3);
  const sync = { ...context, event: { ...context.event, action: "synchronize" } };
  assert.equal(await consume(sync, request), false);
  await publish(sync, reviewed(), request);
  assert.deepEqual([...labels], ["keep"]);
  assert.equal(comments.length, 0);
});

test("synchronize recovers a coalesced retry once for the current PR head", async () => {
  const { labels, comments, request } = fixture("ai-cr:review", "ai-cr:failed");
  const sync = { ...context, event: { ...context.event, action: "synchronize" } };
  const requested = await consume(sync, request);
  assert.equal(requested, true);
  assert.deepEqual([...labels], ["keep"]);
  await publish(sync, reviewed(), request, requested);
  assert.equal(await consume(retry, request), false);
  assert.equal(comments.length, 1);
  assert.deepEqual([...labels], ["keep", "ai-cr:passed"]);
});

test("skipped and incomplete retries leave safe explanations without a verdict", async () => {
  for (const artifact of [{ status: "skipped", head }, { status: "incomplete" }]) {
    const { labels, comments, request } = fixture("ai-cr:review", "ai-cr:passed");
    assert.equal(await consume(retry, request), true);
    assert.deepEqual([...labels], ["keep"]);
    await publish(retry, artifact, request);
    assert.match(comments[0].body, /No verdict/);
    assert.deepEqual([...labels], ["keep"]);
  }
});

test("missing, malformed and wrong-head results produce no verdict or raw errors", async () => {
  for (const artifact of [undefined, { ...reviewed(), head: "c".repeat(40) }, reviewed(11),
    { ...reviewed(), number: 999, error: "secret" }]) {
    const { labels, comments, request } = fixture("ai-cr:failed");
    await assert.rejects(publish(context, artifact, request), /Review unavailable/);
    assert.match(comments[0].body, /technical error/);
    assert.ok(comments[0].body.includes(head));
    assert.doesNotMatch(comments[0].body, /secret|Failed/);
    assert.deepEqual([...labels], ["keep"]);
  }
});

test("closed, retargeted and stale events cannot change another revision's verdict", async () => {
  for (const change of [{ state: "closed" }, { base: { ...base, ref: "other" } },
    { base: { ...base, sha: "c".repeat(40) } }, { head: { sha: "d".repeat(40) } }]) {
    const { pr, comments, labels, request } = fixture("ai-cr:passed");
    Object.assign(pr, change);
    assert.equal(await consume(context, request), false);
    await publish(context, reviewed(6), request);
    assert.equal(comments.length, 0);
    assert.deepEqual([...labels], ["keep", "ai-cr:passed"]);
  }
});

test("head races during comment and label publication leave history but no stale verdict", async () => {
  for (const endpoint of ["comments", "labels"]) {
    const { pr, comments, labels, request } = fixture();
    await publish(context, reviewed(), async (...args) => {
      const response = await request(...args);
      if (args[0] === "POST" && args[1].endsWith(endpoint)) pr.head = { sha: "c".repeat(40) };
      return response;
    });
    assert.equal(comments.length, 1);
    assert.deepEqual([...labels], ["keep"]);
  }
});

test("partial label failure surfaces as an error and retry reconciles without a duplicate", async () => {
  const { labels, comments, request } = fixture();
  await assert.rejects(publish(context, reviewed(), async (...args) => {
    const response = await request(...args);
    if (args[0] === "POST" && args[1].endsWith("labels")) throw new Error("Timeout");
    return response;
  }), /confirm review label/);
  assert.deepEqual([...labels], ["keep"]);
  await publish(context, reviewed(), request);
  assert.equal(comments.length, 1);
  assert.deepEqual([...labels], ["keep", "ai-cr:passed"]);
});

test("model-supplied Markdown, HTML, mentions and bidi overrides are inert", async () => {
  const { request, comments } = fixture();
  const report = reviewed();
  const attack = "`\n@team <img src=x> ![x](https://example.org)\u202e";
  report.review.summary = report.review.findings[0].file = report.review.findings[0].message =
    report.review.scores.security.rationale = attack;
  await publish(context, report, request);
  assert.doesNotMatch(comments[0].body, /@team|<img|!\[|\u202e/);
});
