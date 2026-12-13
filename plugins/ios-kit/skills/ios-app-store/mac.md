# The Mac over SSH

Remote mode only; when Claude runs on the Mac, run these commands directly and skip SSH, the runner and moving code. Setup: [setup.md](setup.md).

`ssh -o BatchMode=yes <mac> '<command>'`. Several apps may share the Mac; each has its own `~/<app>-build/` folder. Touch only your app's folder and its own runner files.

The commands here are POSIX shell: on Windows run them in Git Bash (Claude Code's Bash tool), not PowerShell. In Git Bash give local paths as `/c/Repos/...` or relative: `scp C:/...` reads `C` as a host name.

## What SSH can and can't do

- **Can't sign.** The login keychain is locked to SSH sessions (`errSecInternalComponent`). Unlocking it needs the owner's password, which agents never ask for. Every signed build, for the phone or the store, goes through the phone runner.
- **Can:** unsigned and Simulator builds (`-p:CodesignKey=-` for ad-hoc Simulator signing), `xcrun simctl`, `xcrun devicectl` (install, uninstall, launch on the phone), `codesign -d` and `security cms -D` to inspect, `security find-identity`, file copies.
- SSH commands get a bare `PATH`. With .NET installed per user (`~/.dotnet`), export `DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH` for every `dotnet` command over SSH. Always export `DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1` too: a leftover MSBuild server from SSH steals the runner's next build and its signing fails (`dotnet build-server shutdown` clears one).

## The phone runner

A small script the owner starts in Terminal at the Mac, where the keychain is open. While that window stays open it watches a folder of request files and, for each, runs the app's build command, then installs and launches the result on the phone. Its source is [ios-phone-runner.sh](ios-phone-runner.sh) beside this file.

**Install** (once per Mac, and again after the plugin updates it; the agent does this):

```sh
ssh <mac> 'mkdir -p ~/ios-phone-runner/apps && echo <phone UDID> > ~/ios-phone-runner/phone'
scp "<this skill's folder>/ios-phone-runner.sh" <mac>:ios-phone-runner/
ssh <mac> 'chmod +x ~/ios-phone-runner/ios-phone-runner.sh'
```

Then the owner opens Terminal on the Mac and runs `~/ios-phone-runner/ios-phone-runner.sh`, leaving the window open. If the Mac already has a runner from elsewhere, read it before replacing it.

**Files:**

```
~/ios-phone-runner/phone             the iPhone's UDID
~/ios-phone-runner/apps/<app>.conf      bash: BUILD (eval'd; may chain with &&), APP (the .app to install), BUNDLE
~/ios-phone-runner/apps/<app>.request   an agent touches it to ask for a build; the runner deletes it
~/ios-phone-runner/apps/<app>.status    running / ok / failed, with the time
~/ios-phone-runner/apps/<app>.log       the last run's output
```

A phone conf for a .NET app:

```bash
BUILD='dotnet build ~/<app>-build/repo/<Project>/<Project>.csproj -f net<ver>-ios -c Release -p:RuntimeIdentifier=ios-arm64'
APP=~/<app>-build/repo/<Project>/bin/Release/net<ver>-ios/ios-arm64/<Project>.app
BUNDLE=<bundle id>
```

- An app with no entitlements is covered by the team's wildcard development profile. One with capabilities (App Group, push, iCloud…) needs a development profile per bundle id: the owner creates them in Xcode first; give them each bundle id and capability value exactly. Pin one with `-p:CodesignProvision=<profile name>`.
- Build for the Simulator over SSH first, so a compile error doesn't cost a trip through the runner. Don't build the same repo over SSH while the runner builds it: both write the same `obj` folders.
- Check that it's running: the request file disappears within a few seconds (or `pgrep -fl ios-phone-runner`). If not, ask the owner to start it.
- One conf per build kind: `apps/<app>.conf` for the phone, `apps/<app>-store.conf` for the App Store `.ipa`. The runner always installs `APP` on the phone after `BUILD`. For a store conf that install may fail ("Attempted to install a Beta profile…", or CoreDevice 4016 when the phone is asleep), and the status reads `failed`. Judge a store build by its log (`EXPORT SUCCEEDED` / `Created the package`, the `.ipa` listed), never by the status.
- Wait with a Monitor loop on `apps/<conf>.status` leaving `running` while `apps/<conf>.request` is gone.
- A command chain where a `grep` finds nothing exits non-zero; end SSH chains you depend on with `; true`, or run the follow-up separately.

## Moving code from the PC

The Mac clone's `origin` is a bundle file, so the PC never pushes anywhere. Send the branch being built, from the repo root:

```sh
b=$(git branch --show-current); f=$(mktemp -d)/app.bundle
git bundle create "$f" "$b"
ssh <mac> 'mkdir -p ~/<app>-build' && scp "$f" <mac>:<app>-build/app.bundle
```

First time: `ssh <mac> "git clone -q -b $b ~/<app>-build/app.bundle ~/<app>-build/repo"`. After that:

```sh
ssh <mac> "cd ~/<app>-build/repo && git fetch -q ../app.bundle $b:refs/remotes/pc/$b"
```

Before moving the Mac to `pc/$b`, compare: `git diff pc/$b --stat` for tracked files, and for untracked ones `git hash-object <f>` against `git rev-parse pc/$b:<f>` (plain `git diff` ignores untracked files). Keep anything unexpected: `git stash push -u -m "<why, date>"`, then `git checkout -B $b pc/$b`. A single uncommitted PC file can go over with `scp` when it is the change being tested.

Unity apps send the exported Xcode project instead: see [unity.md](unity.md).

## Other habits

- Read text from the Mac directly over SSH; copy images to the PC scratchpad with `scp` and look at them there.
- Several images at once: make a contact sheet, with PowerShell `System.Drawing` on Windows (no packages) or ImageMagick `montage` on Linux and macOS; otherwise look at them one by one.
- `xcrun devicectl device uninstall app --device <phone UDID> <bundle>` clears a stale install (a black screen after the splash: iOS restored a scene left by another app with the same bundle id).
- `xcrun devicectl device process launch --device <phone UDID> --console --terminate-existing <bundle>` shows the app's console output until stopped.
- The phone must be unlocked for the runner's install; CoreDevice error 4016 / "unavailable" in `xcrun devicectl list devices` means it is asleep.
