# Tasks: Steady tenant dialog in the end-to-end tests

## PR 01 `01-fix`

- [x] T001 Reproduce: a throwaway probe opens the dialog 30 times and types at once (2 misplaced), then 30 times after Identifier has focus (0 misplaced). The probe is not committed
- [ ] T002 `storefront-design.spec.ts` and `design-system.spec.ts`: wait for Identifier to have focus before typing
- [ ] T004 `access.spec.ts`: the administrator journey gets a 60-second limit
- [ ] T003 Run `./scripts/e2e.ps1` and see all 23 tests pass
