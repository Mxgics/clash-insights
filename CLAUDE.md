# Clash Insights agent guide

Follow [AGENTS.md](AGENTS.md). See [project plan](docs/project-plan.md) and [test plan](docs/test-plan.md).

| Work | Model | How to call |
|---|---|---|
| Scouting, reproducible fixes, localised red tests | Codex Terra, medium | T3 `delegate_task` (codex) |
| Complex implementation, migrations, UI builds, code review (defect finding), conflicting-evidence research | Codex Astra, medium | T3 `delegate_task` (codex) |
| Mechanical extraction from named pages or files | Codex Luna, high | T3 `delegate_task` (codex) |
| Decisions, architectural ambiguity, consequential or irreversible calls, final integration | Claude Opus, medium | main session |
| Precision second look at a risky diff | Claude Sonnet | `Agent` |

One Codex writer at a time; a second only after checking both meters, with `isolation: worktree`. Never use `omc ask codex` unattended: it bypasses approvals and the sandbox. Use a T3 Codex child or `omx mission` with an explicit sandbox. Checks run on a different model family from the work; do small obvious edits directly.

| Tier | Paths |
|---|---|
| Hot | `docs/project-plan.md`, `docs/test-plan.md` |
| Warm | `src/`, `web/src/`, `scripts/`, V1 runbooks |
| Cold | `docs/changes/`, `docs/decisions/`, `docs/runbooks/v2-hosting-auth.md` |
| Regenerable | `bin/`, `obj/`, `node_modules/`, `dist/`, `web/.angular/`, `tmp/`, `work/` |
| Private | `.env*`, `backups/`, local configuration and credentials |
