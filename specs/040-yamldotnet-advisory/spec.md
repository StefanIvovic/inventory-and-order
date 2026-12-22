# Feature Specification: YamlDotNet security update

**Feature Branch**: `040-yamldotnet-advisory`
**Created**: 2026-12-22
**Status**: Approved by the owner on 2026-12-22

## Problem

The repository checks (`tools/RepoChecks`) use YamlDotNet 18.1.1. The GitHub Advisory Database lists GHSA-r5w3-c3gf-w53h for it, "YamlDotNet: recursive node hashing can cause stack exhaustion": severity high, versions below 18.1.2, fixed in 18.1.2. NuGet audit warnings are errors in this repository, so the build and smoke workflows fail on every branch.

## Requirements

- **FR-001**: The repository checks use YamlDotNet 18.1.2.
- **FR-002**: Nothing else changes.

## Success Criteria

- **SC-001**: The repository checks build and pass locally and in CI.
