# ios-kit

Part of the [DevForge plugin catalog](../../README.md). A Claude Code skill for shipping iOS apps to TestFlight and the App Store. Only a Mac can build and sign iOS apps, so it works two ways:

- **Remote:** Claude runs on Windows or Linux, and a Mac on the network builds and signs over SSH.
- **Local:** Claude runs on the Mac itself.

## Setup (once per machine)

```powershell
claude plugin install ios-kit --marketplace DevForgeLLC/claude-plugins
```

If you already added the DevForge catalog, `claude plugin install ios-kit@devforge` is enough.

You need a Mac with Xcode, a paid Apple Developer Program membership, and an iPhone paired with the Mac. For remote use you also need SSH key login from your PC to the Mac. Windows already has the tools (Git Bash or the built-in OpenSSH client); on Linux, install `openssh-client`. The first time you use it, the skill walks you through the setup ([setup.md](skills/ios-app-store/setup.md)), including turning on Remote Login and copying your key to the Mac.

In remote mode, signing runs in a small "phone runner" script ([ios-phone-runner.sh](skills/ios-app-store/ios-phone-runner.sh)) that the skill copies to the Mac. You start it in Terminal on the Mac, because SSH sessions can't use the keychain. Local mode doesn't need it.

## Your machine's values stay local

The skill contains no hostnames, team IDs, certificate names or device IDs. The first time it runs it asks for them and writes `~/.claude/ios-app-store.local.md` on your PC; it reads that file every time after. Keep that file out of every repo.

## Use

Ask Claude for any App Store or TestFlight step: "upload a new build to TestFlight", "make the App Store profile", "why can't I submit my in-app purchases", "answer App Review". The skill (`ios-app-store`) walks the path in order and has you do the browser, Xcode and phone steps one action at a time:

| File | Covers |
| --- | --- |
| `SKILL.md` | Remote or local mode, the nine-step path and the local values file |
| `setup.md` | One-time setup of the Mac, the iPhone and SSH from Windows or Linux |
| `mac.md` | SSH limits, installing and using the phone runner, moving code to the Mac |
| `ios-phone-runner.sh` | The phone runner script for the Mac |
| `signing.md` | App IDs, certificates, App Store profiles, .NET store builds, checking the .ipa |
| `unity.md` | Unity: Xcode export, copying it over, archive and export, font-asset churn |
| `store-connect.md` | Forms, first in-app purchases, TestFlight, App Review |
| `screenshots.md` | Simulator screenshots at the sizes Apple wants |
