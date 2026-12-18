# Clash Insights agent guide

Follow [AGENTS.md](AGENTS.md). See [project plan](docs/project-plan.md) and [test plan](docs/test-plan.md).

Lanes, boundaries and the handoff contract live in `C:\asgard\CLAUDE.md`, which loads automatically above this repo. If it's missing (a detached worktree), default to: Claude decides and integrates; Codex via T3 `delegate_task` does the bulk; one writer per checkout; checks on a different model family.

| Tier | Paths |
|---|---|
| Hot | `docs/project-plan.md`, `docs/test-plan.md` |
| Warm | `src/`, `web/src/`, `scripts/`, V1 runbooks |
| Cold | `docs/changes/`, `docs/decisions/`, `docs/runbooks/v2-hosting-auth.md` |
| Regenerable | `bin/`, `obj/`, `node_modules/`, `dist/`, `web/.angular/`, `tmp/`, `work/` |
| Private | `.env*`, `backups/`, local configuration and credentials |
