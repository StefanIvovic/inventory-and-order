# Implementation Plan: YamlDotNet security update

**Branch**: `040-yamldotnet-advisory` | **Date**: 2026-12-22 | **Spec**: [spec.md](spec.md)

## Approach

Set `YamlDotNet` to 18.1.2 in `tools/Directory.Packages.props`.

## Pull requests

| # | Branch | Kind | Contents |
|---|---|---|---|
| 01 | `01-bump` | dependency | these docs in their own commit, then the version change |

## Checks

`./scripts/test.ps1 -Suite RepoChecks`, then CI.
