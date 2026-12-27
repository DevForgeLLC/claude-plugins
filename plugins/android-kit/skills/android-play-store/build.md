# Upload key and signed .aab

Play takes an Android App Bundle (`.aab`) signed with your **upload key**. With Play App Signing (accepted at the first upload), Google holds the real app signing key; losing the upload key means a Play support request to reset it, not a lost app.

## Upload key (once per app)

Keep it outside every repo, in `<key dir>`:

1. Check the folder first: never overwrite an existing `.jks`.
2. Generate a strong password into `<key dir>/<app>-upload.pass` (one line). Store and key share it (PKCS12). Always read it from the file, never on the command line or in the chat.
3. Make the key:

```sh
keytool -genkeypair -storetype PKCS12 -keystore "<key dir>/<app>-upload.jks" -storepass:file "<key dir>/<app>-upload.pass" -alias <app> -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=<developer name>"
```

4. Record the certificate SHA-256 in the app's release guide: `keytool -list -v -keystore <jks> -storepass:file <pass>`.
5. **Owner:** copy the password into the password manager and back up both files.

## Version

- Version name: shown to users (`1.0.2`).
- Version code: an integer, raised for **every** upload. Play refuses a code it has seen on any track, so a build that never ships still uses up its code.

## Unity

Proven with Unity 6000.6. An editor script with a static method, for example `AndroidBuild.Release()`:

- Refuse to build if:
  - the key or password file is missing;
  - `Time.timeScale` isn't 1: a play-mode tool that left it at 0 gets saved into the build, which ships a frozen game;
  - URP only: `Shader.Find` returns null for `Hidden/Universal/CoreBlit` or `Hidden/Universal/CoreBlitColorAndDepth`. The editor is still importing, and a player without them throws every frame.
- Save the current values, set them, build, restore them in `finally`, so neither path nor password lands in `ProjectSettings.asset`:
  - `PlayerSettings.Android.useCustomKeystore = true`, `keystoreName`, `keystorePass`, `keyaliasName`, `keyaliasPass` (same password).
  - `EditorUserBuildSettings.buildAppBundle = true`.
  - Debug symbols in the bundle, so Play's crash reports have function names: `UnityEditor.Android.UserBuildSettings.DebugSymbols.level = SymbolTable`, `.format = IncludeInBundle`. The upload grows (54 to 76 MB in one game); the download doesn't.
  - Restore the keystore name through the raw property, because the setter writes `{inproject}: ` for an empty name: `new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings")).FindProperty("AndroidKeystoreName")`, set `stringValue`, `ApplyModifiedPropertiesWithoutUndo()`.
  - Clear both passwords, then `AssetDatabase.SaveAssets()`.
- `BuildPipeline.BuildPlayer` with `BuildTarget.Android` to `Builds/Android/<App>-<version>-<code>.aab` (outside `Assets/`, git-ignored). Throw if the result isn't `Succeeded`.
- Player settings worth setting once: ARM64, IL2CPP, min SDK 26 or higher, target SDK "highest installed", adaptive icon.

Run it one of two ways, never both at once (only one Unity process can open a project):

- **Editor open:** out of Play Mode, through the Unity MCP's code tool. The call times out but the build carries on (about 3 minutes), so have the code write its result to a file and wait for that file. A build queued with `EditorApplication.delayCall` never runs while the editor is in the background.
- **Editor closed:** the command below. On Windows start `Unity.exe` by its full `C:\Program Files\...` path, not the short `C:\Progra~1` form: Unity bakes the path into its build files, and mixing the two forces a full recompile.

```sh
Unity -batchmode -nographics -projectPath <repo> -buildTarget Android -executeMethod AndroidBuild.Release -quit -logFile <outside the repo>
```

Afterwards:

- Switch the editor back to its usual target.
- `git status` must show no `ProjectSettings.asset` change.
- `<App>-<version>-<code>_BackUpThisFolder_ButDontShipItWithYourGame` can appear beside the `.aab`. Keep it with that build, out of git, and never upload it.

### Files the build rewrites

- **TextCore/TMP font assets with Dynamic population** are emptied when `m_ClearDynamicDataOnBuild` is 1, the default. The app still works: glyphs are made on the phone at first use. Discard the change. If the project pre-fills them on purpose, set it to 0 (internal setting: `new SerializedObject(fontAsset).FindProperty("m_ClearDynamicDataOnBuild")`).
- URP global settings and pipeline assets may get shader-prefilter fields rewritten; decide once whether to commit or discard them.

### Native code in a Unity app

- A `.androidlib` folder under `Assets/Plugins/Android` needs its own `build.gradle` with a `namespace`: Unity's generated one has none and the Android Gradle Plugin refuses it.
- Sharing an image: Unity has no share sheet on Android. A small read-only `ContentProvider` (authority `${applicationId}.share`, serving files only from the app's cache folders) plus `Intent.ACTION_SEND`, called through `AndroidApplication.currentActivity`, needs no androidx dependency. Fall back to the clipboard if it throws. A successful build proves nothing here: try Share on a phone.
- Unity IAP 5 uses Google Play Billing; the same product ids as iOS work. Until the products are active the store returns none, so the app must handle an empty store.

## Check the .aab

- Name and size as expected; signed by the upload key: `keytool -printcert -jarfile <aab>` shows the SHA-256 from the release guide.
- Version name: `unzip -p <aab> base/manifest/AndroidManifest.xml | grep -a -o "<version>"`. The Play upload page shows the version code.
- Permissions: `unzip -p <aab> base/manifest/AndroidManifest.xml | grep -a -oE "(android\.permission|com\.android\.vending)\.[A-Z_]+" | sort -u`. In-app products need `com.android.vending.BILLING`; every other one should be expected.
- Native code: `unzip -l <aab> | grep "lib/"` lists only the ABIs you meant (`arm64-v8a`).
- Symbols, if wanted: `BUNDLE-METADATA/.../debugsymbols` is in the listing.
- Your own Java/Kotlin classes and manifest entries made it: unpack `base/dex/classes.dex` and `base/manifest/AndroidManifest.xml` and search them.
- Unity with URP: `unzip -p <aab> 'base/assets/bin/Data/globalgamemanagers.assets*' | grep -a -o "Hidden/Universal/CoreBlit[A-Za-z]*" | sort -u` lists `CoreBlit` and `CoreBlitColorAndDepth`.
