# Feature Specification: Build and test housekeeping

**Feature Branch**: `034-build-and-test-hygiene/01-spec` (one branch per pull request, `034-build-and-test-hygiene/NN-step`)

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "Build and test housekeeping." Owner decisions 2026-12-12: (1) shrink the backoffice first download, then set the size limit just above the real size so the warning means something again; (2) one command runs the .NET tests in the pinned Linux SDK container, the same environment as CI, so Linux-only failures show up before pushing. Out of scope: replacing `[SignedIn]` (deferred by the owner) and major version upgrades (the owner decided to stay on .NET 10 and wait for Angular to support TypeScript 7).

## User Scenarios & Testing *(mandatory)*

The users are the developers of this repository. Two things get in their way today.

The backoffice's first download (the code a browser loads before the sign-in page appears) is 733.98 kB, or 156.73 kB compressed. The build warns above 500 kB and fails above 1 MB, so every production build prints a warning that nobody acts on, and new growth goes unnoticed. Part of that download is code used only after sign-in, on a page or in a dialog.

The .NET tests run on the developer's Windows machine, while CI runs them on Linux. A test once passed on Windows and failed in CI because a path was read differently on Linux. Running the tests in the same Linux SDK image as CI today needs a hand-written command, so it is skipped.

### User Story 1 - Smaller first download with a limit that means something (Priority: P1)

A developer builds the backoffice for production. The first download no longer carries code that only pages or dialogs need, and the size limit sits just above the real size, so the build is quiet today and warns as soon as the first download grows noticeably.

**Why this priority**: Every visitor pays for the first download before they can sign in, and a warning that always fires hides real growth.

**Independent Test**: Build the backoffice for production. The first download is smaller than 733.98 kB, the build prints no size warning, and adding a large library to code loaded before sign-in makes the build warn.

**Acceptance Scenarios**:

1. **Given** the production build, **When** it finishes, **Then** the first download is smaller than 733.98 kB and contains no form or dialog code.
2. **Given** the production build, **When** it finishes, **Then** it prints no size warning for the first download.
3. **Given** the size limit, **When** the first download grows by more than the margin recorded in the plan, **Then** the build warns; **When** it grows far beyond that, **Then** the build fails.
4. **Given** a signed-in staff member, **When** they use every page and dialog of the backoffice, **Then** everything works and looks as before (the existing unit, end-to-end and screenshot tests pass unchanged).

---

### User Story 2 - One command runs the .NET tests on Linux (Priority: P2)

A developer about to push runs one command. It runs the .NET test suites in the same Linux SDK image CI uses and reports each suite's result. The developer can also run a single suite.

**Why this priority**: It closes the gap between the developer's machine and CI, but CI already catches these failures, only later.

**Independent Test**: Run the command for one suite and for all suites. Each suite's tests run in the pinned Linux SDK image and pass, the dev stack and the developer's build output are untouched, and no test containers remain afterwards.

**Acceptance Scenarios**:

1. **Given** Docker is running, **When** the developer runs the command with no suite named, **Then** the BuildingBlocks, repository-tool, Identity, Product, Inventory and Gateway suites run in the pinned Linux SDK image, and the command reports each suite's result and fails if any suite fails.
2. **Given** a suite name, **When** the developer runs the command with it, **Then** only that suite runs.
3. **Given** an unknown suite name, **When** the developer runs the command, **Then** it stops before running anything and lists the valid names.
4. **Given** tests that start their own databases and broker, **When** they run through the command, **Then** they reach them from inside the container and pass, as they do in CI.
5. **Given** the dev stack is running and the developer has built the solutions on Windows, **When** the command runs, **Then** no dev container, database or volume is touched, and the developer's own build output on Windows is not changed.
6. **Given** any run, passed, failed or interrupted, **When** it ends, **Then** no container started for the run remains.
7. **Given** the README's Tests section, **When** a developer reads it, **Then** it shows the command, the suite names and what Docker needs.

### Edge Cases

- A suite depends on locally built packages (the building blocks and contracts). The command prepares them the same way CI does before running that suite.
- The developer has uncommitted changes. The command tests the working copy as it is, including new files.
- The image pinned for the SDK changes. The command picks up the new version from the same file, with no edit to the command.
- A test failure in one suite does not stop the other suites when all suites run; the final result is failed.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The backoffice's first download MUST NOT contain code used only by pages or dialogs, where the framework allows it to be loaded later.
- **FR-002**: After FR-001, the first-download size limit MUST be set just above the measured size: the warning at the measured size plus a small margin, and the failure at a larger margin, both recorded with the measurement in the plan.
- **FR-003**: The backoffice MUST behave and look the same as before; the existing unit, end-to-end and screenshot tests MUST pass with no changes to their expectations.
- **FR-004**: One command MUST run the .NET test suites (BuildingBlocks, repository tools, Identity, Product, Inventory, Gateway) in the SDK image pinned in `deploy/versions.env`, either all of them or one named suite.
- **FR-005**: The command MUST prepare locally built packages for each suite the same way CI does.
- **FR-006**: The command MUST let the tests' own throwaway containers work from inside the SDK container.
- **FR-007**: The command MUST NOT touch the dev stack, its databases or volumes, and MUST NOT change build output in the developer's working copy.
- **FR-008**: The command MUST remove every container it started, whether the run passes, fails or is interrupted, and the existing check for leftover test containers MUST stay clean.
- **FR-009**: The command MUST report each suite's result and exit with failure if any suite fails.
- **FR-010**: The README's Tests section MUST describe the command.
- **FR-011**: No service, API or user-visible behavior may change.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: The backoffice first download is smaller than 733.98 kB, and the plan records the new size.
- **SC-002**: A production build of the backoffice prints no first-download size warning.
- **SC-003**: All existing backoffice unit tests and all end-to-end tests, screenshot and contrast checks included, pass unchanged.
- **SC-004**: One command runs all six .NET suites on Linux and they pass, matching CI.
- **SC-005**: After any run of the command, zero containers it started remain and the dev stack is unchanged.

## Assumptions

- The storefront is not part of this feature; its size limit stays as it is.
- The framework's own core code stays in the first download; only application, page, form and dialog code moves.
- "Matching CI" means the same SDK image version and operating system family; CI keeps its current workflows.
- Docker Desktop on Windows is the developer environment; the command is a PowerShell script like the other scripts in `scripts/`.
