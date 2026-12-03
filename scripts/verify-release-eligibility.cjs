'use strict';

const { execFileSync } = require('node:child_process');

function findMergedPullRequest(pulls, sha) {
  if (!Array.isArray(pulls) || !/^[a-f0-9]{40}$/.test(sha)) {
    throw new Error('Invalid pull request data or commit SHA.');
  }
  const matches = pulls.filter(pr => pr && pr.merged_at && pr.state === 'closed' &&
    pr.base?.ref === 'main' && pr.merge_commit_sha === sha);
  if (matches.length !== 1) {
    throw new Error(`Expected exactly one merged main pull request for ${sha}; found ${matches.length}.`);
  }
  return matches[0];
}

function verifyReleaseEligibility(env, run = execFileSync) {
  if (env.GITHUB_EVENT_NAME !== 'push' || env.GITHUB_REF !== 'refs/heads/main') {
    throw new Error('Release eligibility requires a push to main.');
  }
  if (!/^[a-f0-9]{40}$/.test(env.GITHUB_SHA || '') ||
      !/^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(env.GITHUB_REPOSITORY || '')) {
    throw new Error('Invalid repository or event SHA.');
  }
  const api = (...args) => JSON.parse(run('gh', ['api', ...args], { encoding: 'utf8' }));
  const pages = api('--paginate', '--slurp', `repos/${env.GITHUB_REPOSITORY}/commits/${env.GITHUB_SHA}/pulls?per_page=100`);
  if (!Array.isArray(pages) || pages.some(page => !Array.isArray(page))) {
    throw new Error('Unexpected paginated pull request response.');
  }
  const candidates = pages.flat();
  const details = candidates.map(pr => {
    if (!Number.isSafeInteger(pr.number) || pr.number <= 0) throw new Error('Invalid pull request number.');
    return api(`repos/${env.GITHUB_REPOSITORY}/pulls/${pr.number}`);
  });
  return findMergedPullRequest(details, env.GITHUB_SHA);
}

if (require.main === module) {
  try {
    const pr = verifyReleaseEligibility(process.env);
    console.log(`Release eligible: merged PR #${pr.number} at ${process.env.GITHUB_SHA}`);
  } catch (error) {
    console.error(`Release eligibility failed: ${error.message}`);
    process.exitCode = 1;
  }
}

module.exports = { findMergedPullRequest, verifyReleaseEligibility };
