# Contract: `scripts/restore-feed.ps1`

Usage is unchanged: `./scripts/restore-feed.ps1 -Service <name> [-Feed artifacts/packages]`.

## BuildingBlocks pins

Behaviour as today: every `BuildingBlocks.*` pin must share one `x.y.z` version, which is packed from `building-blocks/v<version>` if it is missing from the feed.

## Contracts pins (new)

For each `PackageVersion` whose `Include` ends in `.Contracts`:

1. **Version**: it must be `x.y.z`. If not, the script fails with "`<id>` pin `<v>` is not a tagged release (x.y.z)."
2. **Owning service**: `<Name>.Contracts` maps to the folder `src/services/<name-lowercase>/`. The tag prefix is that folder's `MinVerTagPrefix` from `Directory.Build.props`. A missing folder or prefix fails, naming it.
3. **Already restored**: if `<id>.<version>.nupkg` is already in the feed, the script reports that and moves on.
4. **Missing tag**: the tag `<prefix><version>` must exist. If not, the script fails with "Tag '`<tag>`' does not exist. Fetch tags or release `<id>` `<version>` first."
5. **Pack**: it adds a temporary worktree at the tag, packs only `src/services/<name>/<Name>.Contracts/<Name>.Contracts.csproj` in Release into the feed, and checks that the package now exists. The worktree is always removed.

A service with no contracts pins behaves exactly as before.

## Test seam and CI check

- **New parameter**: an optional `-PackagesProps <path>` replaces `src/services/<Service>/Directory.Packages.props`. `-Service` is still required for messages.
- **CI check**: the `building-blocks` workflow, which already runs for `scripts/**`, gets a step that writes a temporary props file and then:
  1. pins `Identity.Contracts` `0.1.0`, the existing tag `identity-contracts/v0.1.0`, restores into an empty temporary feed, and expects the package to be there;
  2. pins `Identity.Contracts` `9.9.9` and expects a failure naming the missing tag.
