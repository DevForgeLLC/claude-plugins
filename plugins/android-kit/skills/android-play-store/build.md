# Upload key and signed .aab

Play takes an Android App Bundle (`.aab`) signed with your **upload key**. With Play App Signing (accepted at the first upload), Google holds the real app signing key; losing the upload key means a Play support request to reset it, not a lost app.

## Upload key (once per app)

Keep it outside every repo, in `<key dir>`:

```sh
keytool -genkeypair -storetype PKCS12 -keystore "<key dir>/<app>-upload.jks" -alias <app> -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=<developer name>"
```

- Generate a strong password, put it in `<key dir>/<app>-upload.pass` (one line) and use it for both store and key (PKCS12 shares them).
- Record the certificate SHA-256 in the app's release guide: `keytool -list -v -keystore <jks> -storepass:file <pass>`.
- **Owner:** copy the password into the password manager and back up both files.

## Version

- Version name: shown to users (`1.0.2`).
- Version code: an integer, raised for **every** upload. Play refuses a code it has seen on any track, so a build that never ships still uses up its code.

## Unity

Proven with Unity 6000.6. An editor script with a static method, for example `AndroidBuild.Release()`:

- Refuse to build if the key or password file is missing.
- Save the current values, set them, build, restore them in `finally`, so neither path nor password lands in `ProjectSettings.asset`:
  - `PlayerSettings.Android.useCustomKeystore = true`, `keystoreName`, `keystorePass`, `keyaliasName`, `keyaliasPass` (same password).
  - `EditorUserBuildSettings.buildAppBundle = true`.
  - Debug symbols in the bundle, so Play's crash reports have function names: `UnityEditor.Android.UserBuildSettings.DebugSymbols.level = SymbolTable`, `.format = IncludeInBundle`. The upload grows (54 to 76 MB in one game); the download doesn't.
  - Restore the keystore name through the raw property, because the setter writes `{inproject}: ` for an empty name: `new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings")).FindProperty("AndroidKeystoreName")`, set `stringValue`, `ApplyModifiedPropertiesWithoutUndo()`.
  - Clear both passwords, then `AssetDatabase.SaveAssets()`.
- `BuildPipeline.BuildPlayer` with `BuildTarget.Android` to `Builds/Android/<App>-<version>-<code>.aab` (outside `Assets/`, git-ignored). Throw if the result isn't `Succeeded`.
- Player settings worth setting once: ARM64, IL2CPP, min SDK 26 or higher, target SDK "highest installed", adaptive icon.

Run it from the open editor (through the Unity MCP's code tool; the call times out but the build carries on, about 3 minutes) or, with the editor closed:

```sh
Unity -batchmode -nographics -projectPath <repo> -buildTarget Android -executeMethod AndroidBuild.Release -quit -logFile <outside the repo>
```

Afterwards: switch the editor back to its usual target, and check `git status` shows no `ProjectSettings.asset` change.

### Native code in a Unity app

- A `.androidlib` folder under `Assets/Plugins/Android` needs its own `build.gradle` with a `namespace`: Unity's generated one has none and the Android Gradle Plugin refuses it.
- Sharing an image: Unity has no share sheet on Android. A small read-only `ContentProvider` (authority `${applicationId}.share`, serving files only from the app's cache folders) plus `Intent.ACTION_SEND`, called through `AndroidApplication.currentActivity`, works without an androidx dependency. Fall back to the clipboard if it throws.
- Unity IAP 5 uses Google Play Billing; the same product ids as iOS work.

## Check the .aab

- Name and size as expected; signed by the upload key: `keytool -printcert -jarfile <aab>` shows the SHA-256 from the release guide.
- Native code: `unzip -l <aab> | grep "lib/"` lists only the ABIs you meant (`arm64-v8a`).
- Symbols, if wanted: `BUNDLE-METADATA/.../debugsymbols` is in the listing.
- Your own Java/Kotlin classes and manifest entries made it: unpack `base/dex/classes.dex` and `base/manifest/AndroidManifest.xml` and search them.
