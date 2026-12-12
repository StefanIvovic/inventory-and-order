# Tasks: Build and test housekeeping

**Input**: Design documents from `specs/034-build-and-test-hygiene/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, contracts/test-command.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. Backoffice unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `034-build-and-test-hygiene/NN-step` from `master`. Start a phase only after the previous one is merged.
- A pull request holds one kind of change; docs commits come first and separately.
- No comments (scripts included); no attribution; no service, API or user-visible change (FR-011).
- Backoffice paths are relative to `src/web/backoffice/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/034-build-and-test-hygiene/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-first-download` [US1]

**Goal**: the signed-in frame loads after sign-in; the size limit sits just above the new size (research.md R2, R3).

**Independent test**: production build below 500 kB with no warning; every unit and e2e test, screenshots included, passes unchanged.

- [x] T002 [US1] Test first in `src/app/app.spec.ts`: with manual defer behavior, a signed-in session shows the loading progress bar and no shell, and after the deferred block completes shows the shell. See it fail
- [x] T003 [US1] `src/app/app.ts`: `@defer (on immediate)` around `<app-shell />`, with the indeterminate progress bar (`aria-label="Loading"`) as `@placeholder`. See T002 and all other unit tests pass; lint clean
- [x] T004 [US1] Production build: record `Initial total` raw and compressed; confirm no form, list, menu, dialog or overlay code in `main` (stats breakdown)
- [x] T005 [US1] `angular.json` production `initial` budget: warning and error from the T004 size by the rule in research.md R3. Prove it: a build with the warning temporarily set below the size warns (not committed); the committed build is quiet
- [x] T006 [US1] `./scripts/e2e.ps1`: all tests pass with the existing screenshots

---

## Phase 3 — PR 03 `03-linux-tests` [US2]

**Goal**: one command runs the .NET suites in the pinned SDK image (research.md R4, contracts/test-command.md).

**Independent test**: quickstart.md "Linux test command", steps 1–5.

- [x] T007 [US2] Docs commit first: README "Tests" shows `./scripts/test.ps1` and `-Suite`, says it runs the suites in the pinned Linux SDK image like CI, needs Docker running, and leaves the working copy and dev stack alone; keep the host `dotnet test` lines as the quick option
- [x] T008 [US2] `scripts/test.ps1`: `-Suite` validated against the contract's names; per suite: host feed restore where the contract says, one named and labelled `docker run` of `DOTNET_SDK_IMAGE` with the read-only mount, Docker socket and `TESTCONTAINERS_HOST_OVERRIDE`, Docker command line installed, copy without `.git`, `bin`, `obj`, `src/web`, the CI command; `finally` removes the container and runs `scripts/check-test-cleanup.ps1`; `PASS`/`FAIL` lines and exit code
- [x] T009 [US2] Prove the failure paths: unknown suite stops with the list; a deliberately failing test (local, not committed) gives `FAIL` and exit 1 while the next suite still runs; Ctrl+C during a run leaves no `iao.test-run` container and the cleanup check passes
- [x] T010 [US2] Run `./scripts/test.ps1` for all suites: six `PASS`, exit 0; `git status` unchanged; dev containers unchanged before and after

---

## Phase 4 — PR 04 `04-findings` (docs)

- [x] T011 `research.md` "Findings": measured sizes, chosen limit, suite durations, anything that differed from R1–R4; mark T001–T011 done

---

## Dependencies

- Phases run in order 1 → 4, each after the previous pull request merges. Phases 2 and 3 are independent of each other.

## Parallel opportunities

- None worth splitting; each phase is small.

## Implementation strategy

- **MVP**: phase 2 (US1). Phase 3 (US2) follows; phase 4 records what building showed.
