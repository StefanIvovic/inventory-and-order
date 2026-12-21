# Implementation Plan: Steady tenant dialog in the end-to-end tests

**Branch**: `039-e2e-dialog-focus` | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

## Approach

In `tests/e2e/specs/storefront-design.spec.ts` and `tests/e2e/specs/design-system.spec.ts`, `createShop` waits for `expect(dialog.getByLabel('Identifier')).toBeFocused()` before the first `fill`, as `backoffice-tenants.spec.ts` already does.

## Pull requests

| # | Branch | Kind | Contents |
|---|---|---|---|
| 01 | `01-fix` | test | these docs in their own commit, then the two waits |

## Checks

`./scripts/e2e.ps1` locally (23 tests), then CI.
