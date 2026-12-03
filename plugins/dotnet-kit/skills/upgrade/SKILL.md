---
name: dotnet-upgrade
description: Move the repo to the newest installed .NET SDK - target framework, global.json, Microsoft.* packages - checking the official breaking-changes list first.
disable-model-invocation: true
---

Upgrade this repo to the newest GA .NET SDK installed on this machine.

1. Find versions: newest GA SDK from `dotnet --list-sdks` (ignore previews), and the current `<TargetFramework>` in `Directory.Build.props` (and any `.csproj` that still sets its own). If already current, say so and stop.
2. Fetch the official breaking-changes page for the new version (search "breaking changes in .NET <N>" on learn.microsoft.com) and list the items that plausibly affect this repo, based on the packages and app types it uses. Show the user this short list before changing anything.
3. Delegate the upgrade to one `dotnet-kit:implementer` with this brief:
   - Set `<TargetFramework>net<N>.0</TargetFramework>` in `Directory.Build.props`; remove per-project TargetFramework settings that only repeat it.
   - Update `global.json` `sdk.version` to the new SDK version (keep `rollForward: latestMajor`).
   - Update `Microsoft.*` and `System.*` packages in `Directory.Packages.props` to the matching major version, and `Microsoft.CodeAnalysis.BannedApiAnalyzers` to its latest stable. Don't touch other packages without asking.
   - Address the breaking changes from step 2 that apply.
   - Build and test until green.
4. Run the review procedure (`${CLAUDE_PLUGIN_ROOT}/skills/review/SKILL.md`) on the result, then report: what changed, which breaking changes applied, anything the user should test by hand.
