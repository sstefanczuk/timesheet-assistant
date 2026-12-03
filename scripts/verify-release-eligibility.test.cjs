'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { verifyReleaseEligibility } = require('./verify-release-eligibility.cjs');

const sha = 'a'.repeat(40);
const otherSha = 'b'.repeat(40);
const env = { GITHUB_EVENT_NAME: 'push', GITHUB_REF: 'refs/heads/main', GITHUB_SHA: sha, GITHUB_REPOSITORY: 'owner/repo' };
const merged = { number: 12, state: 'closed', merged_at: '2026-01-01T00:00:00Z', base: { ref: 'main' }, merge_commit_sha: sha };
function api(pages, details) {
  return (command, args) => {
    assert.equal(command, 'gh');
    const path = args.at(-1);
    if (path.includes('/commits/')) return JSON.stringify(pages);
    const id = Number(path.split('/').at(-1));
    if (!details[id]) throw new Error('API error');
    return JSON.stringify(details[id]);
  };
}

test('requires one merged PR to main for the exact push SHA across pages', () => {
  const run = api([[{ number: 11 }], [{ number: 12 }]], { 11: { ...merged, number: 11, merge_commit_sha: otherSha }, 12: merged });
  assert.equal(verifyReleaseEligibility(env, run).number, 12);
  assert.equal(verifyReleaseEligibility({ ...env, GITHUB_SHA: otherSha }, run).number, 11);
});

test('fails closed for missing, ambiguous, unmerged, wrong-base and wrong-SHA PRs', () => {
  for (const prs of [[], [{ ...merged, merged_at: null }], [{ ...merged, base: { ref: 'other' } }], [{ ...merged, merge_commit_sha: otherSha }], [merged, { ...merged, number: 13 }]]) {
    const details = Object.fromEntries(prs.map(pr => [pr.number, pr]));
    assert.throws(() => verifyReleaseEligibility(env, api([prs], details)));
  }
});

test('rejects non-push events, wrong branch and API failures', () => {
  for (const input of [{ ...env, GITHUB_EVENT_NAME: 'workflow_dispatch' }, { ...env, GITHUB_EVENT_NAME: 'pull_request' }, { ...env, GITHUB_REF: 'refs/heads/other' }]) {
    assert.throws(() => verifyReleaseEligibility(input, () => { throw new Error('unexpected API call'); }));
  }
  assert.throws(() => verifyReleaseEligibility(env, () => { throw new Error('API error'); }), /API error/);
  assert.throws(() => verifyReleaseEligibility(env, api([{ invalid: true }], {})), /Unexpected/);
});

test('workflow binds eligibility, artifact, release and collision checks to the push build', () => {
  const workflow = fs.readFileSync('.github/workflows/windows.yml', 'utf8');
  assert.match(workflow, /ref: \$\{\{ github\.sha \}\}/);
  assert.match(workflow, /if: github\.event_name == 'push'\s+env:[\s\S]*?node scripts\/verify-release-eligibility\.cjs/);
  assert.match(workflow, /-Commit \$env:GITHUB_SHA/);
  assert.match(workflow, /if: github\.event_name == 'push' && github\.ref == 'refs\/heads\/main'/);
  assert.match(workflow, /needs: build/);
  assert.match(workflow, /"sha=\$env:GITHUB_SHA"/);
  assert.match(workflow, /if \(\$LASTEXITCODE -ne 0\) \{ throw 'Tag creation failed/);
  assert.match(workflow, /github\.event\.pull_request\.number \|\| github\.run_id/);
  assert.doesNotMatch(workflow, /--draft/);
});

test('controlled failure fixture', () => assert.fail('intentional CI verification failure'));
