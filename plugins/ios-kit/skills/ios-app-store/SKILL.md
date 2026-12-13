---
name: ios-app-store
description: Ship an iOS app to TestFlight and the App Store, from a Windows or Linux PC through a Mac over SSH, or on the Mac itself. Use for App Store or TestFlight releases, signing and provisioning profiles, a signed .ipa, App Store Connect forms, first in-app purchases, store screenshots, App Review replies, or building on the Mac and installing on the owner's iPhone. Covers .NET (MAUI/Uno) and Unity apps.
---

# Shipping an iOS app through a Mac

Only a Mac can build and sign an iOS app. Two ways to work:

- **Remote** (Claude on Windows or Linux): the code lives on the PC; a Mac on the network builds and signs over SSH.
- **Local** (Claude on the Mac): everything runs right there. Wherever this skill says `ssh <mac> '<command>'`, run the command directly; skip step 2 and the phone runner, since a Terminal session can use the keychain. The first signing may show a keychain prompt on screen: the owner clicks **Always Allow**.

Either way the owner does every browser, Xcode-GUI and iPhone step. First time on this machine: [setup.md](setup.md).

## This machine's values

Read `~/.claude/ios-app-store.local.md` first. It holds what this skill never contains: remote or local, the Mac's SSH target, the Apple team and its ID, the signing identity names, the phone's UDID, where the phone runner lives, and this machine's worked-example apps. In this skill they appear as `<mac>`, `<TEAMID>`, `<team name>`, `<phone UDID>`.

If the file is missing, ask the owner for each value below, check what you can (over SSH when remote), and write the file. If a check fails, go through [setup.md](setup.md) first. Never copy its values into a repo, an issue or anything public.

| Key | How to find or check it |
|---|---|
| Remote or local | local when Claude runs on the Mac (`uname` says `Darwin`) |
| Mac SSH target (remote) | `user@host`; key login must work: `ssh -o BatchMode=yes <mac> true` |
| Apple team and Team ID | developer.apple.com > Membership; also in `security find-identity -v -p codesigning` on the Mac |
| Store / phone signing identities | `security find-identity -v -p codesigning` over SSH |
| Owner's iPhone UDID | `xcrun devicectl list devices` on the Mac |
| Phone runner (remote) | installed at `~/ios-phone-runner/` on the Mac (see [mac.md](mac.md)) |
| Worked examples | earlier apps on this machine whose release guide and answers file can be copied (none on a first app) |

## Working with the owner

Walk the owner through every browser, Xcode and phone step **one action at a time**: the exact page or menu, the button's label, what the thing is for, and what they see when it worked. Ask for a screenshot when a screen might not match. Answer what they ask in plain words before adding anything else.

## The path

Each step ends when its *done when* holds. Read the reference file named in a step when you reach it.

1. **App ready.** Bundle ids decided (app and each extension), version and build number set (every extension's versions equal the app's), `ITSAppUsesNonExemptEncryption` in Info.plist, privacy manifest(s), opaque icon. *Done when* a Release device build compiles on the Mac. Unity: [unity.md](unity.md).
2. **Mac in sync** (remote only). [mac.md](mac.md): send the PC's branch as a git bundle (or, for Unity, the exported Xcode project); never overwrite the Mac's uncommitted work unseen. *Done when* the Mac's copy equals the PC's.
3. **Ids, certificate, profiles.** [signing.md](signing.md). The owner does this in the browser and Xcode. *Done when* the Mac holds the Apple Distribution identity and one **App Store** profile per bundle id, each with the capabilities the entitlements ask for.
4. **App record.** App Store Connect > Apps > + > New App (name, bundle id, SKU). A new record's version reads **1.0**: have the owner change it to the build's version string on the version page, or the build can't be attached. A first release has no "What's New". In-app purchases: create them now, but read [store-connect.md](store-connect.md) "First in-app purchases" before submitting anything.
5. **Signed .ipa.** [signing.md](signing.md) "Store build". Remote: signing must run through the phone runner (SSH can't reach the keychain). *Done when* every check in "Check the .ipa" passes, including each extension's `application-identifier`.
6. **Upload.** The owner drags the `.ipa` into **Transporter** (Mac App Store, by Apple) and clicks Deliver. Copy the `.ipa` to `~/Desktop` with a clear name (`<App>-<version>-<build>.ipa`) first. *Done when* it says Delivered; Apple emails when processing ends (15–30 min).
7. **TestFlight.** [store-connect.md](store-connect.md) "TestFlight". *Done when* the owner has run the store build on the phone: launch, the main action, any widget or purchase, permissions, the Settings/version screen.
8. **Forms and screenshots.** [store-connect.md](store-connect.md) and [screenshots.md](screenshots.md). *Done when* the version page shows no red "required" markers.
9. **Submit and answer review.** [store-connect.md](store-connect.md) "App Review". Submit with **Manually release this version** so the owner can keep testing the TestFlight build during review.

Every later upload: raise the build number, build, check the .ipa, Transporter, swap the build on the version page.

## Writing it back

Every finding goes into the app's repo: its release guide (what to do), its answers file (what to type), its wiki (what was learned, dated). Machine-specific values go into `~/.claude/ios-app-store.local.md`. Fix this skill too when the finding holds for every app, keeping it free of those values.
