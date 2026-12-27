# android-kit

Part of the [DevForge plugin catalog](../../README.md). A Claude Code skill for shipping Android apps on Google Play. Claude builds the signed `.aab`; you do the Play Console steps, one at a time, with every value prepared for you.

## Setup

```powershell
claude plugin install android-kit --marketplace DevForgeLLC/claude-plugins
```

If you already added the DevForge catalog, `claude plugin install android-kit@devforge` is enough.

You need a Google Play developer account ($25), the JDK's `keytool` (Unity and Android Studio ship one), and an Android phone for testing. The skill walks you through each the first time ([setup.md](skills/android-play-store/setup.md)). No Mac needed.

This path has taken one Unity game from sign-up to live on Google Play. The Play Console steps suit any Android app; the build script steps cover Unity only.

## Your machine's values stay local

The skill contains no account names, contact details or key paths. The first time it runs it asks for them and writes `~/.claude/android-play-store.local.md`. Keep that file, and the upload key, out of every repo.

## Use

Ask Claude for any Play step: "set up my Play developer account", "build a signed .aab", "create the in-app products", "fill in Data safety", "send it to production".

| File | Covers |
|---|---|
| `SKILL.md` | The eleven-step path and the local values file |
| `setup.md` | One-time setup of the computer and the phone |
| `account.md` | Developer account sign-up and verification, payments profile |
| `build.md` | Upload key, version code, Unity `.aab` build, files the build rewrites, checking the `.aab` |
| `console.md` | Create the app, internal testing, one-time products, license testing, App content, store listing, production, after approval |
| `play-store-tags.md` | Every Play game tag, so tags are never guessed |
