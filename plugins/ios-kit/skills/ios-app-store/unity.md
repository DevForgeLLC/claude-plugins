# Unity apps

Unity on Windows can't build an .ipa; it exports an Xcode project, which the Mac archives and signs. On the Mac itself, export to a local folder and skip "To the Mac". On Linux, check that Unity Hub offers **iOS Build Support** for the editor version; if not, export on the Mac. Proven with Unity 6000.6 (a worked example in the local values file has the full release guide).

## Export (PC)

- An editor script with a static method (for example `IosBuild.Device()`) that calls `BuildPipeline.BuildPlayer` for `BuildTarget.iOS` into a folder outside `Assets/` (`Builds/iOS-device`), and restores every setting it changes. In it:
  - `PlayerSettings.iOS.appleEnableAutomaticSigning = true`, `appleDeveloperTeamID = "<TEAMID>"`, manual profile ID empty. A manual-signing export can't use the Xcode-managed wildcard profile ("is Xcode managed, but signing settings require a manually managed profile").
  - After the build, add the Info.plist keys Unity doesn't write: `ITSAppUsesNonExemptEncryption` `<false/>`, and any usage description a native plugin needs (for example `NSPhotoLibraryAddUsageDescription`).
  - URP: check that `Hidden/Universal/CoreBlit` and `CoreBlitColorAndDepth` are in `Data/globalgamemanagers.assets` (`grep -a -o "Hidden/Universal/CoreBlit[A-Za-z]*"`). An export taken while the editor was still reimporting lacked them and the player threw every frame.
- Version: Player Settings `bundleVersion` (version string) and `buildNumber.iPhone` (raise it for every upload).
- Run it from the open editor (through the Unity MCP's code tool; the call times out after about 25 s while the export carries on, so have the code write its result to a file and wait for that file) or, with the editor closed, the editor binary (`Unity.exe` on Windows, `Unity.app/Contents/MacOS/Unity` on macOS, `Unity` on Linux) `-batchmode -nographics -projectPath <repo> -buildTarget iOS -executeMethod IosBuild.Device -quit -logFile <outside the repo>`. An export queued with `EditorApplication.delayCall` never runs while the editor is in the background.
- Afterwards switch the editor back to its usual target.

## Files the export rewrites

- **TextCore/TMP font assets with Dynamic population** emptied by every build (thousands of deleted glyph-table lines in git) when `m_ClearDynamicDataOnBuild` is 1, the default. If the project pre-fills them on purpose, set it to 0 (internal setting: `new SerializedObject(fontAsset).FindProperty("m_ClearDynamicDataOnBuild")`). Not a .gitignore matter: the assets are tracked and referenced by GUID.
- URP global settings and render pipeline assets may get shader-prefilter fields rewritten; decide once whether to commit or discard them.

## To the Mac

Copy the export folder whole (on a home network, about 15–25 s for 5,000 files):

```sh
tar -C Builds/iOS-device -cf - . | ssh <mac> 'rm -rf ~/<app>-build/xcode-device && mkdir -p ~/<app>-build/xcode-device && tar -C ~/<app>-build/xcode-device -xf -'
```

Compare file counts on both sides and re-check the blit shaders on the Mac. Copy the export options plist (below) to `~/<app>-build/`.

## Store build

Archive development-signed (automatic), then export re-signs with Apple Distribution and the App Store profile. Runner conf `~/ios-phone-runner/apps/<app>-store.conf` (local: run `BUILD` directly):

```bash
W=~/<app>-build
BUILD="rm -rf $W/store && cd $W/xcode-device && xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination generic/platform=iOS -derivedDataPath $W/dd-store -archivePath $W/store/<App>.xcarchive -allowProvisioningUpdates archive && xcodebuild -exportArchive -archivePath $W/store/<App>.xcarchive -exportPath $W/store/ipa -exportOptionsPlist $W/ExportOptions-store.plist && ls -la $W/store/ipa/*.ipa"
APP=$W/store/<App>.xcarchive/Products/Applications/<App>.app
BUNDLE=<bundle id>
```

`ExportOptions-store.plist` (keep it in the app's repo): `method` `app-store-connect`, `destination` `export`, `teamID` `<TEAMID>`, `signingStyle` `manual`, `signingCertificate` `Apple Distribution`, `provisioningProfiles` { `<bundle id>` : `<App> AppStore` }, `uploadSymbols` true. The export re-signs the app and `UnityFramework` together.

The runner's install of the archived (development-signed) app works, so the phone gets the same build. Then run every check in [signing.md](signing.md) "Check the .ipa"; `Frameworks/UnityFramework.framework` must also show Apple Distribution and carry `PrivacyInfo.xcprivacy`.

## In-app purchases

Unity IAP (StoreKit 2) needs no entitlement. In the Simulator and before the products are approved, product fetch fails (`ProductFetchFailed`); the game must handle an empty store. First in-app purchases have a special submission order: [store-connect.md](store-connect.md).
