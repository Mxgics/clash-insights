# Clash Insights

Local Angular 22 / ASP.NET Core 10 / PostgreSQL 17 dashboard. Read docs/project-plan.md for phase and acceptance evidence. V1 binds localhost, has no accounts, and uses configuration-managed tracked tags. Demo data must always be labelled and must never trigger upstream calls. Local checks are recorded in docs/test-plan.md. Live API behaviour is unverified until configured credentials permit a smoke test.

Commands: pwsh -File scripts/Start-Local.ps1; pwsh -File scripts/Test-Local.ps1; cd web then npm run build, npm test -- --watch=false, npx playwright test e2e (requires running local host).

Fast checks (no services, use these inside repair loops; pick by affected area):
- Backend (`src/`, `tests/`): `dotnet restore tests/ClashInsights.Tests --locked-mode` then `dotnet test tests/ClashInsights.Tests --no-restore --filter "FullyQualifiedName!~ClashInsights.Tests.DatabaseTests"`. Lock-file changes: restore both projects in locked mode.
- Frontend (`web/`): from `web`, `npm test -- --watch=false` then `npm run build`.
- Compose or Dockerfile: `docker compose config --quiet` (needs Docker, not running containers).

Final gates (need services; run before handing back a change in that area, or leave to CI and say so): `scripts/Test-Local.ps1` needs Docker and the local PostgreSQL from `Start-Local.ps1` (DatabaseTests, migrations); `npx playwright test e2e` needs the running local host. A failure caused by a missing service is an environment blocker: report it rather than editing code.

Keep API keys in local configuration or environment variables, never repository files. Preserve observed timestamps and gaps. No commits, pushes, public hosting or firewall changes without user authorization. Keep numbered plan, ADRs, cause/fix/verification change notes, test plan and versioned runbooks aligned with code. Never claim a planned v2 runbook is executable or validated.
