# Feature Specification: Steady tenant dialog in the end-to-end tests

**Feature Branch**: `039-e2e-dialog-focus`
**Created**: 2026-12-21
**Status**: Approved by the owner on 2026-12-21 ("fix it now")

## Problem

Two end-to-end tests create a shop through the backoffice's Create tenant dialog: `storefront-design` and `design-system`. The dialog moves focus to its first field, Identifier, once it has opened. The tests start typing as soon as the dialog appears, so text meant for Name or First admin email sometimes lands in Identifier. Identifier is then invalid, Create stays disabled, and the test's setup times out after two minutes.

- Seen locally 4 times in about 10 full runs of `./scripts/e2e.ps1` while building feature 038; not yet seen in CI.
- A probe that opened the dialog 30 times and typed at once misplaced the text twice. Waiting for Identifier to have focus first misplaced it 0 times out of 30.
- `backoffice-tenants`, which creates a tenant the same way but first waits for Identifier to have focus, has never failed this way.

A second test, `access.spec`'s "an administrator gives a new staff user … in one dialog", is a journey of about 40 steps across two browser sessions under Playwright's default 30-second limit. It usually takes 16–27 seconds. Twice it took 33–36 seconds on a busy machine and timed out at its last step. Its trace showed no slow step, only every step about a second slower. The owner approved a 60-second limit for that test on 2026-12-21.

## Requirements

- **FR-001**: Every end-to-end test that fills the Create tenant dialog waits until Identifier has focus before it types.
- **FR-002**: The access journey above has a 60-second limit; every other test keeps the default.
- **FR-003**: Only test files change. The dialog keeps its behaviour, and the approved pictures are unchanged.

## Success Criteria

- **SC-001**: The probe misplaces no text in 30 openings when it waits for focus, as the tests now do.
- **SC-002**: The full end-to-end suite passes locally and in CI.
