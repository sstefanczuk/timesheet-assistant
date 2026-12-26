'use strict';

const { execFileSync } = require('node:child_process');
const fs = require('node:fs');

function classify(eventName, event, run = execFileSync) {
  if (eventName === 'workflow_dispatch') return false;
  let base;
  let head;
  if (eventName === 'pull_request') {
    base = event.pull_request?.base?.sha;
    head = event.pull_request?.head?.sha;
  } else if (eventName === 'push') {
    base = event.before;
    head = event.after;
  } else {
    throw new Error('Unsupported event.');
  }
  if (![base, head].every(sha => typeof sha === 'string' && /^[a-f0-9]{40}$/.test(sha) && !/^0+$/.test(sha)) || base === head) {
    throw new Error('Invalid change range.');
  }
  const git = (...args) => run('git', args, { encoding: 'utf8' });
  if (eventName === 'pull_request') {
    base = git('merge-base', base, head).trim();
    if (!/^[a-f0-9]{40}$/.test(base)) throw new Error('Invalid merge base.');
  } else {
    git('merge-base', '--is-ancestor', base, head);
  }
  const result = git('diff', '--no-renames', '--name-only', '-z', base, head, '--');
  if (!result || !result.endsWith('\0')) throw new Error('Empty or incomplete diff.');
  const paths = result.slice(0, -1).split('\0');
  if (paths.some(path => !path)) throw new Error('Invalid diff path.');
  return paths.every(path => /^(?:[^/]+\.md|context\/(?:[^/]+\/)*[^/]+\.md)$/.test(path));
}

if (require.main === module) {
  try {
    const event = JSON.parse(fs.readFileSync(process.env.GITHUB_EVENT_PATH, 'utf8'));
    const docsOnly = classify(process.env.GITHUB_EVENT_NAME, event);
    fs.appendFileSync(process.env.GITHUB_OUTPUT, `docs_only=${docsOnly}\n`);
    console.log(`Documentation only: ${docsOnly}`);
  } catch (error) {
    console.error(`Change classification failed: ${error.message}`);
    process.exitCode = 1;
  }
}

module.exports = { classify };
