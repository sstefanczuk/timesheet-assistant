'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');

const read = file => readFileSync(resolve(__dirname, '..', file), 'utf8').replaceAll('\r\n', '\n');
const workflow = read('.github/workflows/ai-review.yml');
const action = read('.github/actions/ai-review/action.yml');
const windows = read('.github/workflows/windows.yml');
const jobs = Object.fromEntries([...workflow.split('\njobs:\n')[1]
  .matchAll(/^  ([\w-]+):\n((?:    [^\n]*\n|\n|    [^\n]+$)+)/gm)]
  .map(([, name, body]) => [name, body]));
const { consume, prepare, infer, publish } = jobs;

test('main PR events queue per PR, but unrelated labels cannot displace reviews', () => {
  assert.match(workflow, /^on:\n  pull_request_target:\n    branches: \[main\]\n    types: \[opened, labeled, synchronize\]\n\npermissions: \{\}/m);
  assert.doesNotMatch(workflow, /paths(-ignore)?:|\.fork\b|\.actor\b|\.user\.type/);
  const eligible = "github.event.action != 'labeled' || github.event.label.name == 'ai-cr:review'";
  assert.ok(workflow.includes("group: ai-review-${{ (" + eligible +
    ") && github.event.number || format('ignored-{0}', github.run_id) }}"));
  assert.match(workflow, /cancel-in-progress: false/);
  assert.ok(consume.includes('if: ' + eligible + '\n'));
  assert.match(consume, /publish\.js consume/);
  assert.match(prepare, /needs: consume\n    if: needs\.consume\.outputs\.review == 'true'/);
  assert.match(infer, /needs: prepare\n    if: needs\.prepare\.outputs\.status == 'ready'/);
});

test('each job checks out trusted base code without persisted credentials', () => {
  assert.deepEqual(Object.keys(jobs), ['consume', 'prepare', 'infer', 'publish']);
  for (const body of Object.values(jobs)) {
    assert.equal(body.match(/uses: actions\/checkout@/g)?.length, 1);
    assert.match(body, /ref: \$\{\{ github\.event\.pull_request\.base\.sha \}\}\n          persist-credentials: false/);
    assert.match(body, /runs-on: ubuntu-latest/);
  }
  for (const [, ref] of workflow.matchAll(/uses: (\S+)/g)) {
    if (ref !== './.github/actions/ai-review') assert.match(ref, /^actions\/[\w-]+@[0-9a-f]{40}$/);
  }
  assert.doesNotMatch(workflow + action, /pull_request\.head|github\.head_ref|git (?:checkout|switch)|github\.event\.pull_request\.(?:title|body)/);
  assert.match(prepare, /node packages\/code-reviewer\/dist\/ci\/diff\.js/);
  assert.match(prepare, /GIT_CONFIG_VALUE_0=/);
});

test('write permissions are isolated and only inference receives a model key', () => {
  for (const body of [consume, publish]) {
    assert.match(body, /permissions:\n      contents: read\n      pull-requests: write/);
    assert.match(body, /GITHUB_TOKEN: \$\{\{ github\.token \}\}/);
  }
  for (const body of [prepare, infer]) {
    assert.match(body, /permissions:\n      contents: read/);
    assert.doesNotMatch(body, /: write/);
  }
  assert.doesNotMatch(consume + prepare + publish, /secrets\.|OPENAI_API_KEY/);
  assert.doesNotMatch(infer + action, /github\.token|GITHUB_TOKEN/);
  assert.match(infer, /timeout-minutes: 10\n/);
  assert.match(infer, /uses: \.\/\.github\/actions\/ai-review/);
  assert.match(infer, /api-key: \$\{\{ secrets\.OPENAI_API_KEY \}\}/);
  const [build, analyze] = action.split('- name: Analyze prepared changes');
  assert.match(build, /npm ci --ignore-scripts/);
  assert.doesNotMatch(build, /inputs\.api-key/);
  assert.match(analyze, /OPENAI_API_KEY: \$\{\{ inputs\.api-key \}\}/);
});

test('artifacts are attempt-specific, short-lived, and unavailable reviews still reach the publisher', () => {
  const transfers = workflow.match(/^          name: ai-.+$/gm);
  assert.equal(transfers.length, 4);
  for (const name of transfers) assert.ok(name.endsWith('-${{ github.run_id }}-${{ github.run_attempt }}'));
  for (const body of [prepare, infer]) {
    assert.match(body, /path: \$\{\{ runner\.temp \}\}\/review\.json\n          retention-days: 1\n          if-no-files-found: error/);
  }
  assert.match(prepare, /status == 'ready' && 'input' \|\| 'result'/);
  assert.match(publish, /needs: \[consume, prepare, infer\]\n    if: always\(\) && needs\.consume\.outputs\.review == 'true'/);
  assert.match(publish, /continue-on-error: true\n        uses: actions\/download-artifact@/);
  assert.match(publish, /RESULT_READY: \$\{\{ steps\.result\.outcome == 'success' \}\}/);
  assert.match(publish, /if \[\[ "\$RESULT_READY" != true \]\]; then result=""; fi/);
  assert.match(publish, /publish\.js publish "\$result"/);
  assert.doesNotMatch(workflow, /run-id:|repository:|github-token:/);
});

test('the Windows build and release are independent of advisory review', () => {
  assert.match(windows, /group: windows-/);
  assert.match(windows, /build:\n    if: always\(\)\n    needs: \[classify, full-build\]/);
  assert.doesNotMatch(windows, /ai-cr:|ai-review|code-reviewer/);
  assert.doesNotMatch(workflow, /windows\.yml|group: windows-|^  (build|release):/m);
});
