'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const { classify } = require('./classify-docs-only.cjs');

const base = 'a'.repeat(40);
const head = 'b'.repeat(40);
const pr = { pull_request: { base: { sha: base }, head: { sha: head } } };
const push = { before: base, after: head };
function git(paths, calls = []) {
  return (command, args) => {
    assert.equal(command, 'git');
    calls.push(args);
    if (args[0] === 'merge-base') return args[1] === '--is-ancestor' ? '' : `${base}\n`;
    return paths.map(path => `${path}\0`).join('');
  };
}

test('only root and context Markdown changes use the fast path', () => {
  for (const paths of [['README.md'], ['context/a/deep.md', 'context/b.md'], ['README.md', 'context/a.md']]) {
    assert.equal(classify('pull_request', pr, git(paths)), true);
  }
  for (const paths of [['src/a.md'], ['docs/a.md'], ['.github/workflows/windows.yml'], ['README.md', 'scripts/a.cjs'], ['context/a.md', 'src/a.cs']]) {
    assert.equal(classify('pull_request', pr, git(paths)), false);
  }
});

test('handles added, deleted and renamed paths conservatively using a complete diff', () => {
  const calls = [];
  assert.equal(classify('push', push, git(['context/old.md', 'src/new.md'], calls)), false);
  assert.deepEqual(calls[0], ['merge-base', '--is-ancestor', base, head]);
  assert.deepEqual(calls[1], ['diff', '--no-renames', '--name-only', '-z', base, head, '--']);
  assert.equal(classify('push', push, git(['context/new.md'])), true);
  assert.equal(classify('push', push, git(['context/deleted.md'])), true);
});

test('rejects invalid ranges, missing history and incomplete diffs', () => {
  for (const event of [{ before: '', after: head }, { before: '0'.repeat(40), after: head }, { before: base, after: base }]) {
    assert.throws(() => classify('push', event, git(['README.md'])));
  }
  assert.throws(() => classify('push', push, () => { throw new Error('missing history'); }));
  assert.throws(() => classify('push', push, git([])), /Empty or incomplete/);
  assert.throws(() => classify('push', push, (cmd, args) => args[0] === 'diff' ? 'README.md' : ''), /Empty or incomplete/);
  assert.equal(classify('workflow_dispatch', {}, () => { throw new Error('unexpected'); }), false);
  assert.throws(() => classify('other', {}, git([])));
});

test('required gate handles successful, failed, skipped and cancelled dependencies', () => {
  const fs = require('node:fs');
  const { spawnSync } = require('node:child_process');
  const workflow = fs.readFileSync('.github/workflows/windows.yml', 'utf8');
  assert.match(workflow, /build:\s+if: always\(\)\s+needs: \[classify, full-build\]/);
  assert.match(workflow, /full-build:\s+needs: classify\s+if: needs\.classify\.outputs\.docs_only == 'false'/);
  assert.match(workflow, /release:[\s\S]*?needs: \[build, full-build\]/);
  const script = workflow.match(/run: \|\r?\n((?:          (?:if|exit)[^\r\n]*\r?\n){4})/);
  assert.ok(script, 'required gate script exists');
  const bash = process.platform === 'win32' ? 'C:\\Program Files\\Git\\bin\\bash.exe' : 'bash';
  for (const [classification, docs, full, expected] of [
    ['success', 'true', 'skipped', 0], ['success', 'false', 'success', 0],
    ['failure', 'true', 'skipped', 1], ['cancelled', 'true', 'skipped', 1],
    ['success', 'false', 'failure', 1], ['success', 'false', 'cancelled', 1],
    ['success', 'false', 'skipped', 1], ['success', '', 'skipped', 1],
    ['success', 'true', 'failure', 1]
  ]) {
    const result = spawnSync(bash, ['-c', script[1]], { env: { ...process.env, CLASSIFY_RESULT: classification, DOCS_ONLY: docs, FULL_BUILD_RESULT: full } });
    assert.equal(result.status, expected, `${classification}/${docs}/${full}: ${result.stderr}`);
  }
});
