# V1 verification — 2026-09-08

## Executed checks
- npm ci: successful locked restoration; audit reported zero vulnerabilities.
- npm run build (web): production build passed without budget warnings, approximately 285 kB initial raw bundle.
- npm test -- --watch=false (web): 6 tests passed across 5 suites.
- ./scripts/Test-Local.ps1: locked NuGet restore and 21 backend tests passed. Includes a fresh isolated PostgreSQL database with migrations, 30,240 recent observations plus older observations, history range coverage, independent advisory lock connections, retained successful data, retention cleanup, and a collector restart respecting persisted throttling.
- npx playwright test (web): 4 tests passed in managed Chromium. Desktop 1440x1000 and mobile 390x844; navigation, exact history, 7-day selection, empty/error/stale states, keyboard navigation, all-section axe checks and HTTP range/tag validation. No axe violations; no horizontal mobile page overflow; no page errors in the primary journey.
- ./scripts/Test-Backup.ps1: dump restored into a separate temporary database; count and earliest/latest timestamps matched. 2,311 demo snapshots persisted across application/database restarts and were not reseeded. Verification database removed after the successful comparison; backup retained locally.
- GET /health returned healthy; server listens on 127.0.0.1:5188; PostgreSQL binds 127.0.0.1:55432. .env and backups are excluded by gitignore.

## Evidence and reproduction
Run PowerShell 7 from the repository: ./scripts/Start-Local.ps1. In another terminal run ./scripts/Test-Local.ps1 and ./scripts/Test-Backup.ps1. Frontend commands run from web. Install browser binaries once with npx playwright install chromium. Do not run npm ci while builds/tests use node_modules. Screenshots are generated at web/test-results/dashboard-desktop.png and dashboard-mobile.png; test-results is ignored.

## Limits and remaining gates
The original automated upstream client tests use synthetic responses. Live clan integration was subsequently verified on 2026-09-18 as recorded below. User acceptance of the rendered UI is pending. There is no public deployment, automated off-device backup or v2 auth. Existing baseline commit 35e69b9 was observed; this verification task made no commits or pushes and created no additional worktree.


## Profile/theme follow-up — 2026-09-08
Tailwind/SCSS build passes without budget warnings. Frontend suite expanded to 10 tests, browser suite to 6 tests. Profile coverage includes persistent name/tag/range, preferred-player selection, explicit and device-following themes, reset, corrupt storage parsing, blocked storage and API downtime. Dark mode axe checks cover Overview, Players, Clan, Wars, Collection and My profile; mobile light profile has no overflow or axe violations. See changes/002-profile-themes.md.

## Live clan integration — 2026-09-18
- Reviewed official public Getting Started guidance: https://developer.clashofclans.com/#/getting-started . Keys use JWTs and allowed outgoing IPs; responses are UTF-8 JSON with HTTP status codes. Full endpoint documentation redirects to login and was not accessible in this session.
- Direct authenticated GET /v1/clans/%23REDACTED returned 200 and the locally tracked clan with 40 members. GET /v1/clans/%23REDACTED/currentwar returned 403 with reason accessDenied.
- Actual background collector persisted a Live clan observation at 2026-09-18 07:50:50.459868 UTC; PostgreSQL inspection confirmed 40 roster entries and isWarLogPublic=false. War failure persisted separately without a fabricated war snapshot.
- GET /health returned healthy. GET /api/dashboard returned Live mode, the matching clan and roster, successful clan attempt and contextual war-denial status. Browser verification displayed LIVE MODE, the locally tracked clan, 40 members, and the observed timestamp.
- ./scripts/Test-Local.ps1 passed all 23 backend tests, including isolated PostgreSQL tests and added 401/403 war handling cases.
- git check-ignore confirmed appsettings.Local.json is excluded. Local configuration is explicitly excluded from publishing. No secret values were printed in command output or stored in tracked files.
- No frontend changes; frontend suites were not rerun. Private-war success, live player detail, actual 429 throttling and full portal endpoint-reference review remain unverified. Earlier mocked coverage is not evidence of those live cases.

## Launch-readiness implementation — 2026-09-19

Executed on the uncommitted working tree:

- `./scripts/Test-Local.ps1`: 28/28 backend tests passed, including isolated PostgreSQL, public allowlist filtering, denied history, incomplete projections, anonymous private-route rejection, security headers, and explicit identity allowlisting.
- `npm test -- --watch=false`: 12/12 Angular tests passed.
- `npm run build`: passed without warnings; 544.33 kB initial raw and 149.62 kB estimated transfer. The higher explicit 600 kB initial budget accounts for Sentry; component style budget remains enforced at 5 kB. Critical-CSS inlining is disabled because Angular's inline loader is incompatible with the strict script CSP; styles remain minified and external.
- `npx playwright test e2e`: 6/6 passed in Chromium, including desktop/mobile, keyboard, axe, all sections, stale/error states, profile persistence, and public history validation.
- Local smoke: `/health/live` and the public dashboard returned 200; private API returned 401; CSP, `nosniff`, frame denial and public cache behavior were present. The loopback Live workspace remained readable.
- `npm audit`: zero known vulnerabilities. Both API and test projects reported no vulnerable direct or transitive NuGet packages from the configured sources.
- Production `docker build` completed successfully as `clash-insights:launch-readiness` using Node 24.19, .NET SDK/runtime 10, locked restores, Angular build, and non-root runtime.
- `./scripts/Test-Backup.ps1`: restored 2,322 snapshots into an isolated database and matched the count and time range (`2026-08-23` through `2026-09-19`). The verified local dump remains ignored under `backups/`.
- `git diff --check` is clean after removing the two trailing blank lines. Tracked-file checks found no `.env`, local settings, dependency/build folders, backups, or generated hashed web assets. The full two-commit patch scan found only documented CI placeholders and scripts that generate/read the ignored random local database password; no credential-shaped value was found. A dedicated launch-time scanner such as GitHub secret scanning or Gitleaks remains required.

Still required before hosted launch: container runtime smoke with hosted staging configuration; Render/Azure staging proof; real Auth0 failure/session testing; Sentry scrubbing inspection; WebKit/Firefox/Safari/device review; Lighthouse baselines; three approved public clans; staging restore/rollback rehearsal; and user visual acceptance. Full-history scanning and GitHub settings verification were completed by the later public-source release evidence below.

## Public source release — 2026-09-22 to 2026-09-25

Executed against a clean index export under ignored `work/release-check`, without personal local configuration or database volumes:

- Locked .NET restore and Release build passed with zero warnings/errors; 29/29 tests passed, including the new Demo no-service-resolution regression and isolated PostgreSQL integration. EF tool restoration and migration listing succeeded. API and test dependency audits reported no known vulnerabilities.
- Locked npm installation, 12/12 Angular tests and production build passed. Initial bundle: 583.86 kB raw, 155.41 kB estimated transfer; no budget warnings. npm audit reported zero vulnerabilities.
- Chromium Playwright: 6/6 passed, including keyboard navigation, desktop/mobile accessibility, history validation, profile persistence, themes and storage/API failures.
- Loopback smoke: readiness, public Demo dashboard and session returned 200; anonymous private dashboard returned 401; browser security headers were present.
- Docker image `clash-insights:public-release-check` built successfully from the clean candidate. Image user is non-root (1654), UI is packaged, and neither `.env` nor `appsettings.Local.json` is present. Runtime on a Docker internal network with no internet egress returned 200 for readiness, public Demo data and static UI, and 401 for anonymous private access. Compose validation passed.
- Isolated Demo backup/restore matched 2,311 observations and exact bounds: `2026-09-08 09:05:30.730246+00` through `2026-09-22 08:05:30.730246+00`. All source observations were Demo. Restore database was removed after comparison.
- Checksum-verified Gitleaks 8.30.0 detected a synthetic canary, then reported no findings across all 10 fetched commits or the candidate source files. Historical real clan identifiers were absent from fetched history; no rewrite was needed. A scan of existing GitHub content and 18 downloaded Actions run logs also reported no findings or identifying local clan/path matches. GitHub had no releases, artifacts, issue comments or PR review comments at inspection time; existing PRs were Dependabot updates.
- Historical real clan identifiers are redacted for publication; original timestamps and observed outcomes are retained. No live upstream requests or credential changes were needed.

Publication completed on 2026-09-25 through passing pull requests into `develop` and `main`; the final `main` push run passed. GitHub reports the repository public with `main` as default and MIT detected. Both branches require the Backend, Web, Browser, Compose and Secrets checks with up-to-date branches and resolved conversations; force pushes and deletion are disabled and administrators are included. Actions default permissions are read-only, action SHA pinning is enforced, and workflows from all external contributors require approval. Dependabot security updates, secret scanning, push protection and private vulnerability reporting are enabled. Anonymous GitHub API access confirmed public visibility. Hosted application launch remains unverified and separate.

## Dependency refresh — 2026-09-26

- The coordinated refresh resolved all Angular runtime/build packages to 22.1.7, TypeScript to 6.0.3, jsdom to 30.1.1, Microsoft ASP.NET Core/EF packages and `dotnet-ef` to 10.0.12, Sentry.AspNetCore to 6.11.1, and coverlet.collector to 10.0.1. Npgsql remains 10.0.3. Both NuGet lockfiles and the npm lockfile were regenerated.
- `npm ci` completed without a peer-dependency bypass. `npm test -- --watch=false` passed 12/12 tests across 7 files. `npm run build` passed with a 544.39 kB initial raw bundle and 149.55 kB estimated transfer. `npm audit` reported zero vulnerabilities.
- Locked API and test restores passed. The Release build completed with zero warnings and errors; the database-independent Demo isolation regression passed 1/1. Both API and test NuGet vulnerability audits reported no vulnerable direct or transitive packages. Compose configuration validation and `git diff --check` passed.
- Vitest 5.0.1 is not included: registry metadata for `@angular/build` 22.1.7 requires Vitest `^4.0.8`; Angular build 22.2.0 is the first checked version that accepts Vitest 5. The batch therefore retains compatible Vitest 4.1.11 instead of committing a forced unsupported peer graph.
- Docker Desktop 4.89.0 failed before starting its engine because newly created Windows Unix-domain runtime sockets could not be renamed. The failed runtime-only directories were moved to reversible quarantine paths; images, volumes, and factory settings were not changed. PostgreSQL-backed backend tests, EF migration listing against PostgreSQL, Playwright, image build/runtime, Demo no-egress, and backup/restore were not executed locally in this batch and require a working Docker engine or passing branch CI.
- GitHub Actions run 36236922561 for commit `90914e2` completed successfully in 1m58s. Backend, Web, Compose, Browser, and Secrets all passed; the Web summary reported 7/7 test files and 12/12 tests. This supplies Linux PostgreSQL integration, EF migration listing, Chromium accessibility/journey, Compose validation, and full-history/current-file Gitleaks evidence for the dependency commit. The workflow does not build/run the production Docker image or perform backup/restore, so those two gates remain locally blocked rather than inferred from Compose success.
- Dependency PR #24 passed Backend, Web, Browser, Compose, and Secrets and merged into `develop` as `39f8879`. Eight covered Dependabot pull requests were closed as superseded; TypeScript 7 and Vitest 5 were closed with explicit Angular compatibility explanations.
- Promotion PR #25 passed the same required checks in GitHub Actions run 36442971733 and merged the dependency batch to `main` as `a557455`. Final `main` push run 36443269374 then passed all five jobs; the three dependency-update validation runs triggered by the merge also completed successfully. GitHub API verification on 2026-09-28 confirmed `main` remains the default branch. This maintenance promotion is not tagged; the first planned annotated tag and GitHub Release remain `v1.0.0` after final V1 acceptance.
- No Live-mode request was made, and no local identifiers or secrets were printed or added to tracked files.

## Dependabot follow-up — 2026-09-28

- Consolidated Dependabot PRs #26-#32 into one compatibility-tested graph: Angular runtime/build/CLI/compiler 22.2.0, Vitest 5.0.2, Prettier 3.9.9, Sentry Angular 11.1.0, coverlet.collector 10.1.0, Microsoft.NET.Test.Sdk 18.10.1, and xunit.runner.visualstudio 4.0.0. TypeScript remains 6.0.3 and jsdom remains 30.1.1.
- Sentry 11 removes `sendDefaultPii` and defaults to broader collection. The browser configuration now uses explicit restrictive `dataCollection` settings for user data, cookies, headers, bodies, query parameters, GenAI, database, queue, GraphQL, and stack-frame variables. The build proves the v11 option shape; no Sentry credentials or live events were used.
- `npm ci` completed without a peer-dependency bypass. Angular/Vitest passed 12/12 tests across 7 files; the production build completed at 558.25 kB initial raw and 154.27 kB estimated transfer; `npm audit` reported zero vulnerabilities.
- Both projects restored in locked mode. The Release build completed with zero warnings and errors, and all 22 database-independent backend tests passed. Both NuGet vulnerability audits reported no vulnerable direct or transitive packages.
- The full 29-test backend run stopped only at the PostgreSQL integration guard because the required isolated connection was not supplied. Docker-backed PostgreSQL, Playwright, Compose, and full-history secret scanning remain branch-CI gates for this batch; they are not inferred from the local checks.
- GitHub Actions run 36448616797 for commit `ad17f9e` passed Backend, Web, Browser, Compose, and Secrets. This supplies the PostgreSQL integration, migration listing, Chromium journey/accessibility, Compose, and repository-history secret-scan evidence that was unavailable locally.

## GitHub repository hardening — 2026-10-01

- GitHub API inspection confirmed `main` as the default branch; strict required checks, resolved conversations, blocked force pushes/deletions, and administrator enforcement on both `main` and `develop`; read-only default Actions permissions; and enabled Dependabot security updates, secret scanning, and push protection.
- Repository merge settings now permit merge commits only and automatically delete merged branches. Squash and rebase merges are disabled to preserve the documented branch ancestry.
- CodeQL default setup is configured for C# and JavaScript/TypeScript with the default query suite, remote threat model, standard runner, and weekly schedule. Initial run 36829973670 completed successfully for both languages and the code-scanning API reported zero open alerts.
- `Analyze (csharp)` and `Analyze (javascript-typescript)` are required on both protected branches in addition to Backend, Web, Browser, Compose, and Secrets. On PR #38, CI runs 36830388353 and 36830423248 passed the existing five jobs, while CodeQL run 36830420579 passed both required language analyses and its aggregate check. The pull request became cleanly mergeable with all seven required contexts satisfied.

## Scheduled backup retention — 2026-10-01

- Docker Desktop 29.7.2 was available again. The existing PostgreSQL 17 service started healthy without recreating its volume.
- `Backup-Scheduled.ps1` rejected a relative destination and a zero retention count before backup work. Holding its per-destination lock caused an overlapping invocation to fail before dump creation. PowerShell parsed the script successfully and Compose configuration validation remained clean.
- Three consecutive real backups were written to an ignored absolute test destination with `RetentionCount 2`. Every dump restored into a unique isolated database and matched the source values: 2,322 snapshots from `2026-08-23 21:10:54.043852+00` through `2026-09-19 13:51:34.89116+00`.
- The third successful verification removed exactly the oldest matching verified dump. A fourth verified run after the concurrency guard was added again kept exactly two matching dumps, retained the non-prunable lock file, and left no `clash_restore_*` verification databases. No unverified or unrelated file was eligible for pruning.
- The established regressions also passed with Docker available: `scripts/Test-Local.ps1` passed all 29 backend tests including isolated PostgreSQL integration, and `scripts/Test-Backup.ps1` restored a fresh dump and matched the same 2,322-snapshot count and time range.
- Windows Task Scheduler instructions are documented but no task was created. The ignored test dumps are local verification artifacts, not an off-device backup.

## Vite dev-server advisory override — 2026-12-18

- Dependabot alert 32 (GHSA-p4f5-76q4-ffq7) flagged vite 8.3.5. An npm override now resolves vite 8.3.8 for `@angular/build`, `@vitejs/plugin-basic-ssl`, `vitest` and `@vitest/mocker` (`npm ls vite`).
- Every lock entry resolves from registry.npmjs.org with an integrity hash. `npm ci` installed cleanly; 7 test files and 12 frontend tests passed; the production build completed.
- `ng serve --host 127.0.0.1` on the patched vite returned HTTP 200 with `<app-root>`, then was stopped.
- `npm audit` no longer lists vite. Moderate development-only findings for `@angular/build`, `@angular/cli`, `css-what` and `semver` remain for a separate update.

## Angular 22.3 update — 2026-12-18

- Framework packages and `@angular/compiler-cli` are now 22.3.4; `@angular/build` and `@angular/cli` are 22.3.2. The vite override was removed: `@angular/build` now pins vite 8.3.8 (`npm ls vite`). `css-what` is 8.1.0.
- `npm audit` found 0 vulnerabilities. Every lock entry resolves from registry.npmjs.org with an integrity hash.
- `npm ci` installed cleanly; 7 test files and 12 frontend tests passed; the production build completed. `ng serve --host 127.0.0.1` returned HTTP 200 with `<app-root>`, then was stopped.

## War finaliser - 2026-12-31

- 41 backend tests passed with only PersistentHistoryAndCollectorRecovery excluded. Coverage includes scheduling, latest observations, missing data, incomplete capture and Demo isolation.
- 13 Angular tests passed across seven files. Production build passed.
- Review run on throwaway PostgreSQL 17 passed all 45 backend tests, including both tag collisions and the collector deadline. Returning the hourly interval failed the five-minute wake assertion. Playwright remains for CI. No Live requests were made.

## Activity estimates — 2026-12-31

- 64 backend tests passed with PersistentHistoryAndCollectorRecovery excluded. The 23 new cases cover signal rules, thresholds, gaps, membership and merging.
- 14 Angular tests passed across seven files, including relative time, unavailable data and Quiet/Inactive filtering. Production build passed.
- The first throwaway PostgreSQL 17 run passed 66 backend tests with 0 failures, including projection, visibility and fresh Demo assertions.
- After merging the war fixes, 69 backend tests passed on throwaway PostgreSQL 17 with 0 failures. All 14 Angular tests passed, including switching from Quiet or inactive to Inactive and back to All members. Production build passed. Playwright remains for CI. No Live requests were made.
