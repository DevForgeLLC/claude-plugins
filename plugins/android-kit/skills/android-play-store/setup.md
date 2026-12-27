# One-time setup

Check each part with the command shown and skip what already passes. An Android app builds on Windows, Linux or a Mac; no second computer is needed.

## The computer

1. **Unity apps:** the project's editor version needs **Android Build Support** with **OpenJDK** and **Android SDK & NDK Tools** (Unity Hub > Installs > the version > Add modules). Check: the editor's `PlaybackEngines/AndroidPlayer` folder holds `SDK`, `NDK` and `OpenJDK` (on Windows under `Editor/Data`).
2. **keytool** makes and checks the upload key. Check: `keytool -help`. Not on the PATH? Unity has one in `AndroidPlayer/OpenJDK/bin`, Android Studio in its `jbr/bin`.
3. **A key folder** outside every repo, `<key dir>`, that the owner backs up.
4. `unzip` for checking the `.aab`: Git Bash has it on Windows.

Optional, for reading a phone's log when a build crashes: `adb` (in `AndroidPlayer/SDK/platform-tools`).

## The phone

- Any Android phone with Google Play, signed in with a Google account that is on `<testers list>`. It can be a tester's phone; the owner doesn't need one.
- Installing from internal testing needs no cable and no developer mode.
- Only for `adb logcat`: Settings > About phone > tap **Build number** seven times, then Developer options > **USB debugging**, connect the cable and accept the prompt. Check: `adb devices` lists the phone as `device`.

## The accounts

The Play developer account and payments profile: [account.md](account.md). Identity, organization and bank checks can each take days, so start them before the app is finished.
