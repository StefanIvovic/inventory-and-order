# Quickstart: Build and test housekeeping

## Backoffice first download (User Story 1)

1. Production build in the Node image (README, Tests). Expected: `Initial total` below 500 kB, no budget warning.
2. Backoffice unit tests and lint in the Node image. Expected: all pass, including the defer test.
3. `./scripts/e2e.ps1`. Expected: every test passes with the existing screenshots; nothing to update.
4. Signed out at http://localhost:8080/backoffice/: the sign-in card appears; signed in: the progress bar shows briefly, then the frame, as before.

## Linux test command (User Story 2)

1. `./scripts/test.ps1 -Suite Nope`. Expected: stops at once and lists the valid names.
2. `./scripts/test.ps1 -Suite BuildingBlocks`. Expected: `PASS BuildingBlocks`, exit 0.
3. `./scripts/test.ps1`. Expected: `PASS` for all six suites, exit 0.
4. During a run, press Ctrl+C. Expected: `docker ps -a --filter label=iao.test-run` is empty, and `scripts/check-test-cleanup.ps1` passes.
5. After any run: `git status` shows no change in the working copy, apart from the ignored package feed, and the dev stack's containers are unchanged (`docker ps` before and after).

See [contracts/test-command.md](contracts/test-command.md) for the suites and commands.
