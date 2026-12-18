# 011: Angular 22.3 update

Date: 2026-12-18.

Problem: after change 010, `npm audit` still reported four moderate development-only findings: `@angular/build` and `@angular/cli` (through `semver` < 7.8.6, a ReDoS in range parsing) and `css-what` < 8.1.0 (selector injection and stack exhaustion).

Cause: Angular CLI 22.2.x depends on a vulnerable `semver`, and the lock held `css-what` 8.0.0 under `@angular/build` → `beasties`.

Change: update the Angular framework packages and `@angular/compiler-cli` to 22.3.4, and `@angular/build` and `@angular/cli` to 22.3.2, the latest patches in each family. Remove the vite override from change 010, because `@angular/build` 22.3.2 pins vite 8.3.8 itself. Update `css-what` to 8.1.0 within its existing range. To resolve the exact Angular peer pins together, only the `@angular/*`, `@angular-devkit/*` and `@schematics/*` lock entries were regenerated; other entries changed only where the new Angular tooling required it.

Verification: `npm audit` reports 0 vulnerabilities; vite resolves to 8.3.8 everywhere without an override; every lock entry resolves from registry.npmjs.org with an integrity hash. `npm ci`, 12 frontend tests and the production build passed, and `ng serve` on 127.0.0.1 returned HTTP 200 with the app shell. Results are recorded in `docs/test-plan.md`.

Limits: browser end-to-end tests need the running local host and run in CI. `dts-resolver` 3.0.0, under `@angular/build` → `rolldown-plugin-dts`, is deprecated upstream; it has no advisory.

Recovery: revert this change through a pull request. If reverting to Angular 22.2, restore the change 010 vite override.
