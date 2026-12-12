# Research: Build and test housekeeping

Measured on 2026-12-12 at master `d74a5d2`, production build in the pinned Node image.

## R1. What is in the backoffice first download

- **Finding**: the first download is one file, `main`, 672.6 kB of the 733.98 kB total. It holds the app shell code: `App`, `SignIn`, `Unavailable`, `Shell` (top bar, side menu, theme menu, breadcrumbs, footer) and their Material modules. The largest parts are Angular core (133 kB), router (85 kB), CDK overlay (56 kB, for the menus and tooltips), forms (42.5 kB), list (32.6 kB), sidenav (32.5 kB), button (32.1 kB), menu (28.7 kB) and dialog (23.1 kB plus 13.4 kB CDK dialog).
- **Why forms and dialog are there**: no file in the first download imports `@angular/forms`; the Material list module does (its selection list is a form control), and the shell uses the list for the side menu. The shell imports `MatDialog` to close open dialogs when the session ends.
- **Experiment 1**: shell imports only the list parts it uses and drops `MatDialog`: 703.01 kB. The dialog left; forms stayed, because the list module keeps it.
- **Experiment 2**: the shell is loaded only after sign-in (`@defer` around `<app-shell />` in `App`): **497.06 kB** (115.22 kB compressed), down from 733.98 kB (156.73 kB). Forms, list, sidenav, menu, tooltip, overlay, toolbar and dialog all leave the first download. What remains is Angular core, router, HTTP, the sign-in and unavailable cards, buttons, the progress bar and the icon registry.

## R2. Load the signed-in frame after sign-in

- **Decision**: `App` wraps `<app-shell />` in `@defer (on immediate)` with the existing indeterminate progress bar as the placeholder. The sign-in, unavailable and loading screens stay in the first download.
- **Rationale**: everything in the shell is used only by a signed-in user, so a visitor who is not signed in never needs it (FR-001). The shell's own chunk starts loading as soon as the session says signed-in, behind the progress bar the app already shows while loading. The shell's `closeAll` on destroy stays: it moves with the shell into its chunk, and a root `closeAll` still closes dialogs opened from pages (`MatDialog.openDialogs` on the page route delegates to the root's list).
- **Guard**: a unit test renders the placeholder and then the shell with manual defer behavior; the existing app, shell and e2e tests (screenshots included, which wait for no progress bar) prove nothing else changed.
- **Alternatives**: slimming the shell's imports (Experiment 1, only 31 kB); replacing the Material nav list with plain links (rejected: changes the side menu the owner likes and the screenshots); lazy loading `SignIn` instead (rejected: it is what a visitor sees first).

## R3. Size limit

- **Decision**: after R2, the production `initial` budget becomes warning at the measured size plus about 5%, rounded up to 10 kB, and error at about 20% above the measured size, rounded up to 50 kB. With 497 kB measured: warning 530 kB, error 600 kB. The real numbers are recorded in Findings after the change is built.
- **Rationale**: the build is quiet today and warns at the first noticeable growth (FR-002). A failing limit far below 1 MB stops a large accidental import in CI.
- **Alternatives**: keep 500 kB / 1 MB (rejected: would sit 3 kB above the warning on day one, and the error is twice the size).

## R4. Run the .NET suites in the pinned SDK image

- **Experiment**: `src/building-blocks/BuildingBlocks.slnx` in `DOTNET_SDK_IMAGE` (`mcr.microsoft.com/dotnet/sdk:10.0.405-alpine3.24`), repository mounted read-only and copied into the container without `.git`, `bin`, `obj` and `src/web`, Docker socket mounted, `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal`.
  - First run: 282 of 290 passed. All 8 failures were `docker` missing: some tests call the Docker command line to inspect or stop their containers. CI's runner has it; the SDK image does not.
  - With `apk add --no-cache docker-cli` first: 290 of 290 passed in 3 min 11 s. Testcontainers reached its Postgres and RabbitMQ containers through `host.docker.internal`; no Testcontainers container remained afterwards.
- **Decision**: a script `scripts/test.ps1` with `-Suite` (`all`, the default, or one of `BuildingBlocks`, `RepoChecks`, `Identity`, `Product`, `Inventory`, `Gateway`). Per suite it:
  1. on the host, restores the local package feed with `scripts/restore-feed.ps1 -Service <name>` for the services, as CI does;
  2. runs one `docker run` of `DOTNET_SDK_IMAGE` read from `deploy/versions.env`, named `iao-tests-<random>` and labelled, with the repository mounted read-only, the Docker socket, `TESTCONTAINERS_HOST_OVERRIDE`, installs the Docker command line, copies the working copy into the container (new and uncommitted files included) and runs the suite's `dotnet test` command exactly as its CI workflow does;
  3. in `finally`, removes the named container if it still exists (Ctrl+C), then runs `scripts/check-test-cleanup.ps1`.
  It prints one line per suite and exits 1 if any failed; with `all` it runs every suite even after a failure.
- **Rationale**: the copy keeps the container's `bin` and `obj` away from the developer's (FR-007), and a read-only mount guarantees it. The same commands and image as CI make the run match CI (FR-004). The Docker command line comes from the pinned image's own Alpine repository; it is a client only, and the server is Docker Desktop.
- **Alternatives**: mount the working copy read-write (rejected: Linux `obj` files would break the developer's Windows build); a named volume as NuGet cache (rejected: principle VII allows only anonymous volumes for tests, and CI restores without a cache too); a custom test-runner image with the Docker command line baked in (rejected for now: one more image to pin and build for a 5-second install).

## R5. Delivery

- **Decision**: four pull requests: 01 spec, 02 backoffice first download and limit, 03 test command with the README, 04 tasks done and findings.

## Findings

What building it showed, where it differs from the decisions above:

- **First download (R2, R3)**: 497.06 kB raw, 115.22 kB compressed, as in Experiment 2. No form, list, menu, dialog, overlay, sidenav or tooltip code is left in it. Limit: warning 530 kB, error 600 kB. A build with the warning set to 490 kB warns; the committed build is quiet. The e2e run passed with the existing screenshots.
- **Defer test (T002)**: Angular remembers per component that a deferred block's code has loaded, so after one test in the run has loaded the shell, the next renders it at once, and a placeholder test passes or fails by test order. The test instead checks that the frame sits in exactly one deferred block and that the block completes into the frame. Two existing tests wait for the deferred block before answering the shell's request.
- **Test output (R4)**: the first draft lost the suites' output, because inside a PowerShell function a command's output becomes the function's return value; `PASS` then depended only on the exit code. Output now goes to the console (`Out-Host`).
- **How tests reach their containers (R4)**: on Docker Desktop only `host.docker.internal` works. The host network (published ports are not on the container's `localhost` unless Desktop's host networking is enabled), no override (Testcontainers uses `localhost`) and the bridge gateway `172.17.0.1` all failed to start the Ryuk reaper. Through `host.docker.internal`, one Identity run had one Postgres connection timeout (`UserTypeMigrationTests.TenantRuleStillHolds`); the two other Identity runs passed. Treat a lone connection timeout as a flake and run that suite again.
- **Durations, all six suites in one run**: BuildingBlocks 3:55 (290 tests), RepoChecks 0:20 (47), Identity 6:13 (270), Product 4:24 (228), Inventory 6:13 (314), Gateway 0:34 (115); 1,264 tests in about 21.5 minutes. The dev stack's containers and `git status` were the same before and after.
- **Interrupt**: killing the Docker client mid-run reported `FAIL`, removed the runner container and left no test containers. Ctrl+C reaches the same `finally` block but was not pressed during the check.
