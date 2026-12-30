---
name: github-flow
description: Datily's git and GitHub flow - branch, commit, push, PR, CI, squash merge and clean up. Use for any commit, branch, push, PR, review, merge or "is this PR ready" in this repo.
---

# GitHub flow for Datily

Follow the same standard as Yuzuy: squash-merged PRs into `main` with **signed** commits, linear history, green `backend` and `desktop-frontend` checks, and a branch up to date with `main`.

## Branch and commit

- Start from an updated `main`: `feat/`, `fix/`, `chore/`, `docs/` or `refactor/` plus a short name.
- An API contract change and the `desktop/` code that uses it should share a PR.
- Commit messages: English, imperative, capitalised, no prefix (`Fix Garmin token exchange and daily health sync`). Explain the why in the body when it isn't obvious.
- Stage specific paths, and run the checks in `GEMINI.md` for what you touched.

## Pull request

Open it with `pull_request_create` when available (it links the PR to the thread), otherwise `gh pr create`. Body:

```markdown
## What
<what changes and why>

## Tests
<what ran locally and the result>

## Packages
<new dependencies and why, or "None">
```

- To wait for CI, use `watch_pull_request` and end the turn.
- **Branch behind `main`:** `git fetch && git rebase origin/main`, then `git push --force-with-lease`. Never use GitHub's "Update branch" or `gh pr update-branch`: it leaves commits that break linear history / signed commit rules.
- Run a code review before merging a PR that touches authentication, `X-Sync-Secret`, stored secrets, or a database migration.

## Merge and clean up

With green CI and nothing blocking: `gh pr merge <n> --squash` (or `pull_request_merge`). Then:

```bash
git switch main && git pull --ff-only
.claude/skills/github-flow/cleanup.sh <n> [other local branches of the same work]
```

The script exists because `git branch --merged` never lists squash-merged branches. If it keeps something, look at why and tell the owner; don't force it.
