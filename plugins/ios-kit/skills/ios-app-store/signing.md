# Signing: ids, certificate, profiles, the store .ipa

Two kinds of signing, and they never mix:

| | Phone (development) | App Store (distribution) |
|---|---|---|
| Identity | Apple Development | Apple Distribution |
| Profiles | Xcode-managed "iOS Team Provisioning Profile: <bundle id>" | manual, type **App Store** (some pages say "App Store Connect") |
| Installs on | registered devices | nowhere directly; TestFlight and the store only |

## Ids (developer.apple.com > Certificates, IDs & Profiles > Identifiers)

Xcode's **automatic signing** (the phone runner's builds) already registers App IDs and App Groups on the account, named `XC <reversed bundle id>` and `XC group …`. The identifier matters, the name doesn't. The Identifiers page shows App IDs; the drop-down at its top right switches to **App Groups**. Each App ID, opened, lists its capabilities; **App Groups > Configure** shows the linked group. Register only what's missing. An app with an extension needs one App ID per bundle id, each with the same capabilities (App Group). In-App Purchase is on by default for an explicit App ID.

## Certificate (owner, Xcode)

Xcode > Settings… > Accounts > the Apple Account > the team > **Manage Certificates…** > **+** > **Apple Distribution** > Done. Check first whether it exists: `security find-identity -v -p codesigning` over SSH. Its private key lives only in that Mac's keychain.

## App Store profiles (owner, browser)

developer.apple.com/account > Profiles > **+** > under Distribution choose **App Store Connect** > Continue > pick the App ID by identifier > Continue > tick the Apple Distribution certificate > Continue > name it `<App> AppStore` (and `<App> Widget AppStore` for an extension) > Generate. Capabilities come from the App ID automatically. Then Xcode > Settings > Accounts > team > **Download Manual Profiles**. Leave the Xcode-managed development profiles alone.

Check them over SSH (Xcode 27 keeps them in `~/Library/Developer/Xcode/UserData/Provisioning Profiles/`):

```sh
cd ~/Library/Developer/Xcode/UserData/Provisioning\ Profiles/ && for f in *; do security cms -D -i "$f" > /tmp/p.plist; echo "$(plutil -extract Name raw /tmp/p.plist) | $(plutil -extract Entitlements.application-identifier raw /tmp/p.plist) | get-task-allow $(plutil -extract Entitlements.get-task-allow raw /tmp/p.plist)"; grep -A3 application-groups /tmp/p.plist | grep string || true; done
```

An App Store profile has `get-task-allow false` and no device list.

## Store build (.NET)

Remote: write `~/ios-phone-runner/apps/<app>-store.conf` and request it. Local: run the same `BUILD` in the terminal. Start from a worked example's store conf if the local values file lists one; otherwise from this (an app without extensions):

```bash
P=~/<app>-build/repo/<Project>
BUILD="rm -rf $P/bin/Release $P/obj/Release && dotnet publish $P/<Project>.csproj -f net<ver>-ios -c Release -p:RuntimeIdentifier=ios-arm64 -p:ArchiveOnBuild=true '-p:CodesignKey=Apple Distribution: <team name> (<TEAMID>)' '-p:CodesignProvision=<App> AppStore' && ls -la $P/bin/Release/net<ver>-ios/ios-arm64/publish/*.ipa"
APP=$P/bin/Release/net<ver>-ios/ios-arm64/<Project>.app
BUNDLE=<bundle id>
```

Gotchas, each of which broke or would have broken a build:

- **Clean first:** delete the extension's `DerivedData` and the app's `bin`/`obj` for `Release/net*-ios/ios-arm64`, so nothing development-signed is reused.
- **Commas split MSBuild `-p:` values.** A certificate name with a comma needs `%2C`: `'-p:CodesignKey=Apple Distribution: <team name with %2C> (<TEAMID>)'`, plus `'-p:CodesignProvision=<App> AppStore'`. Build with `dotnet publish -f net*-ios -c Release -p:RuntimeIdentifier=ios-arm64 -p:ArchiveOnBuild=true`; the `.ipa` lands in `bin/Release/net*-ios/ios-arm64/publish/`.
- **An Xcode-built extension next to a framework target:** `PROVISIONING_PROFILE_SPECIFIER` on a scheme build reaches every target, and a framework rejects a profile. Build each target with `-target`, `CODE_SIGN_STYLE=Manual`, `CODE_SIGN_IDENTITY="Apple Distribution"`, the profile only on the extension, and `SYMROOT`/`OBJROOT` set to the usual `DerivedData/Build/Products` and `DerivedData/Build/Intermediates.noindex` so the csproj still finds the products.
- **dotnet re-signs app extensions with exactly their `CodesignEntitlements`.** A hand-written entitlements file (only the App Group) strips `application-identifier`, team id, `beta-reports-active` and `get-task-allow`, which App Store upload checks against the embedded profile. For device builds point `CodesignEntitlements` at Xcode's processed entitlements, `<…>/Intermediates.noindex/<Project>.build/Release-iphoneos/<Target>.build/<Target>.appex.xcent`. They follow whichever profile Xcode signed with, so the phone build stays correct too. Simulator builds keep the hand-written file.

Trim warnings (IL2104 for CoreLib/Uno.Xaml/Microsoft.iOS, MT4174, MT4196) are known SDK/Uno noise; one naming the app's own assemblies needs fixing before upload.

Unity: archive and export instead, see [unity.md](unity.md).

## Check the .ipa

Unzip it in a `mktemp -d` folder on the Mac and confirm every line:

- `Info.plist` of the app and each extension: bundle ids, `CFBundleShortVersionString` and `CFBundleVersion` equal everywhere, `UIDeviceFamily`, `ITSAppUsesNonExemptEncryption` false, `MinimumOSVersion`, every usage-description key the app needs.
- `codesign -dvv <bundle>`: `Authority=Apple Distribution: …` for the app, each `.appex` and each embedded framework.
- `codesign -d --entitlements - --xml <bundle> | plutil -p -`: every bundle has `application-identifier` `<TEAMID>.<its bundle id>`, `get-task-allow` false, and its capabilities (App Group).
- `security cms -D -i <bundle>/embedded.mobileprovision | plutil -extract Name raw -o - -`: the App Store profile names.
- `PrivacyInfo.xcprivacy` in the app and each extension (Unity: in `UnityFramework.framework`).
- `xcrun assetutil --info <app>/Assets.car`: the 1024 icon `Opaque: true`.
- `codesign --verify --deep --strict <app>` passes.

Every new upload needs a higher build number (and each extension's `CURRENT_PROJECT_VERSION`).
