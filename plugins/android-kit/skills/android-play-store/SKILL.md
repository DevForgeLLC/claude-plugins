---
name: android-play-store
description: Ship an Android app to Google Play from Windows, Linux or a Mac. Use for Google Play releases, the Play Console developer account sign-up and verification, the payments profile, the upload key and a signed .aab, internal testing, one-time in-app products and license testing, App content forms (content rating, data safety, target audience), the store listing, screenshots, store tags, and production review. Proven with a Unity app.
---

# Shipping an Android app on Google Play

Claude builds the signed `.aab` on this machine. The owner does every Play Console step in the browser. Play Console layout and form fields below are as seen in December 2026, when the first app to take this path went live. First time on this machine: [setup.md](setup.md).

## This machine's values

Read `~/.claude/android-play-store.local.md` first. It holds what this skill never contains. In this skill they appear as `<developer name>`, `<public email>`, `<key dir>`, `<testers list>`.

If the file is missing, ask the owner for each value below, check what you can, and write the file. If a check fails, go through [setup.md](setup.md) first. Never copy its values into a repo, an issue or anything public.

| Key | What it is, and how to check it |
|---|---|
| Developer account | organization or personal; the name shown on Play |
| Public contact | email (and optional phone) shown on the developer profile and to EU users; never a personal one |
| Upload key folder | outside every repo, for example `%USERPROFILE%\keys`; one `.jks` and one `.pass` per app. `git -C <key dir> rev-parse` must fail |
| Testers list | the email list used by internal testing and license testing |
| Release standard | does a release go live when Google approves it (managed publishing off)? Ask once |
| Worked examples | earlier apps on this machine whose release guide and answers file can be copied (none on a first app) |

## Working with the owner

Walk the owner through every console step **one action at a time**: the menu path, the button's label, what the thing is for, what they see when it worked. Ask for a screenshot when a screen might not match. Answer what they ask in plain words first. When the console shows a notice this skill doesn't cover, look it up in Google's current help, not from memory.

## The path

Each step ends when its *done when* holds. Read the file named in a step when you reach it.

1. **Developer account** (once per account). [account.md](account.md). *Done when* the home page shows no "Action required" tasks.
2. **Payments profile** (once per account, only for paid apps or in-app products). [account.md](account.md) "Payments profile". *Done when* the bank account is verified and the 15% fee enrollment is accepted.
3. **App ready.** Application id decided (it can never change), version name and version code set, target SDK at Play's current minimum, adaptive icon, Android back button handled. *Done when* a signed `.aab` builds: [build.md](build.md).
4. **Create the app.** [console.md](console.md) "Create the app".
5. **Internal testing.** [console.md](console.md) "Internal testing". *Done when* a tester installs it from Play on a phone.
6. **In-app products** (if any). [console.md](console.md) "One-time products" and "License testing". Needs step 5 first.
7. **App content.** The live privacy page must name Android first. [console.md](console.md) "App content". *Done when* Dashboard > Set up your app shows every task done.
8. **Store listing.** [console.md](console.md) "Store listing"; tags only from [play-store-tags.md](play-store-tags.md).
9. **Phone check.** A tester runs the internal build: launch, every main feature, a purchase on the test card, sharing, back button. Write down what was *not* tried.
10. **Production.** [console.md](console.md) "Production". *Done when* the changes are submitted on Publishing overview.
11. **After approval.** [console.md](console.md) "After approval". *Done when* the store link opens the listing and the app's website points to it.

Every later upload: raise the version code, build, check the `.aab`, upload to internal testing, check on a phone, promote to production, submit for review.

## Writing it back

Every finding goes into the app's repo: its Android release guide (what to do), its answers file (what to type; share the iOS one if there is one and list only the Play differences) and its wiki (what was learned, dated). Record each submission, approval and go-live the day it happens: a later session can't see the Play Console. Machine-specific values go into `~/.claude/android-play-store.local.md`. Fix this skill too when the finding holds for every app, keeping it free of those values.
