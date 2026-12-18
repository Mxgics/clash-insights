# 010: Vite dev-server advisory override

Date: 2026-12-18.

Problem: Dependabot alert 32 (critical, GHSA-p4f5-76q4-ffq7, CVE-2026-140097): Vite >= 8.3.0, < 8.3.7 lets a network-exposed development server run remote code. The lock resolved vite 8.3.5 as a transitive development dependency of `@angular/build` and `vitest`.

Cause: `@angular/build` pins vite exactly. 22.2.6 and the latest 22.2.x patch (22.2.8) both pin 8.3.5, so no Angular 22.2 update clears the alert.

Change: add an npm `overrides` entry forcing vite 8.3.8, the latest 8.3 patch, and regenerate `web/package-lock.json`. Vite 8.3.8 needs rolldown 1.2.19, so npm nests that copy (with its optional platform bindings) under vite, while Angular keeps rolldown 1.2.16.

Rationale: a patch-level override within the vite minor that Angular expects is the smallest change that removes the vulnerable range. The local dev server already binds 127.0.0.1, which limits exposure, but the alert is critical and the dependency is unconditional.

Verification: `npm ls vite` shows 8.3.8 everywhere; all lock entries resolve from registry.npmjs.org with integrity hashes; npm clean install, 12 frontend tests and the production build passed; `ng serve` on 127.0.0.1 returned HTTP 200 with the app shell. `npm audit` no longer reports vite. Results are recorded in `docs/test-plan.md`.

Limits: four moderate development-only audit findings remain (`@angular/build`, `@angular/cli`, `css-what`, `semver`) and are out of scope here. Browser end-to-end tests run in CI.

Recovery: remove the override when an `@angular/build` release pins vite >= 8.3.7, then regenerate the lock. To revert, drop the `overrides` block and run `npm install`, accepting the vulnerable range.

Superseded: change 011 (Angular 22.3) removed this override; `@angular/build` 22.3.2 pins vite 8.3.8.
