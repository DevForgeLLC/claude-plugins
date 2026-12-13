# ios-kit

Part of the [DevForge plugin catalog](../../README.md). A Claude Code skill for shipping iOS apps when the code lives on a Windows PC and a Mac on the network does the building and signing.

## Setup (once per machine)

```powershell
claude plugin install ios-kit --marketplace DevForgeLLC/claude-plugins
```

If you already added the DevForge catalog, `claude plugin install ios-kit@devforge` is enough.

You need: a Mac with Xcode reachable over SSH with key login, an Apple Developer account, and an iPhone paired with the Mac. Signing runs in a small "phone runner" script you start in Terminal on the Mac (SSH sessions can't use the keychain); the skill describes the shape it expects.

## Your machine's values stay local

The skill contains no hostnames, team IDs, certificate names or device IDs. The first time it runs it asks for them and writes `~/.claude/ios-app-store.local.md` on your PC; it reads that file every time after. Keep that file out of every repo.

## Use

Ask Claude for any App Store or TestFlight step: "upload a new build to TestFlight", "make the App Store profile", "why can't I submit my in-app purchases", "answer App Review". The skill (`ios-app-store`) walks the path in order and has you do the browser, Xcode and phone steps one action at a time:

| File | Covers |
| --- | --- |
| `SKILL.md` | The nine-step path and the local values file |
| `mac.md` | SSH limits, the phone runner, moving code to the Mac |
| `signing.md` | App IDs, certificates, App Store profiles, .NET store builds, checking the .ipa |
| `unity.md` | Unity: Xcode export, copying it over, archive and export, font-asset churn |
| `store-connect.md` | Forms, first in-app purchases, TestFlight, App Review |
| `screenshots.md` | Simulator screenshots at the sizes Apple wants |
