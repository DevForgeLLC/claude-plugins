# DevForge Claude Code plugins

Claude Code plugins from DevForge. Add the catalog once, then install the plugins you want.

```powershell
claude plugin install dotnet-kit --marketplace DevForgeLLC/claude-plugins
```

That command adds the catalog (named `devforge`) and installs `dotnet-kit` in one step. Later plugins install with `claude plugin install <plugin>@devforge`.

## Plugins

| Plugin | What it does |
| --- | --- |
| [dotnet-kit](plugins/dotnet-kit/README.md) | Simple, modern .NET with Claude Code: a `/dotnet-kit:start` menu, codebase evaluation with a project wiki, a chief-of-staff workflow, build-enforced architecture defaults, quality gates, and multi-axis review. |
| [unity-kit](plugins/unity-kit/README.md) | Unity games with Claude Code: a `/unity-kit:start` menu, project evaluation with a wiki, a chief-of-staff workflow, batchmode compile and test gates, and multi-axis review. |
| [ios-kit](plugins/ios-kit/README.md) | Ship iOS apps from Windows or Linux through a Mac over SSH, or on the Mac itself: setup, signing, a signed .ipa, TestFlight, App Store Connect, first in-app purchases and App Review, for .NET and Unity apps. Machine-specific values stay in a local file. |
| [android-kit](plugins/android-kit/README.md) | Ship Android apps on Google Play: developer account and verification, payments profile, upload key and signed .aab, internal testing, one-time products, App content forms, store listing and production review. Proven with Unity. |

## Adding a plugin to this catalog

1. Put the plugin in `plugins/<name>/` (or in its own repo and point a `github` source at it).
2. Add an entry to `.claude-plugin/marketplace.json` with the same `name` as the plugin's `plugin.json`.
3. Run `claude plugin validate .` and install it locally before pushing.
