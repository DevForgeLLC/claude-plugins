# The Mac over SSH

`ssh -o BatchMode=yes <mac> '<command>'`. Several apps may share the Mac; each has its own `~/<app>-build/` folder. Touch only your app's folder and its own runner files.

## What SSH can and can't do

- **Can't sign.** The login keychain is locked to SSH sessions (`errSecInternalComponent`). Unlocking it needs the owner's password, which agents never ask for. Every signed build, for the phone or the store, goes through the phone runner.
- **Can:** unsigned and Simulator builds (`-p:CodesignKey=-` for ad-hoc Simulator signing), `xcrun simctl`, `xcrun devicectl` (install, uninstall, launch on the phone), `codesign -d` and `security cms -D` to inspect, `security find-identity`, file copies.
- .NET installed per user (`~/.dotnet`): for every `dotnet` command over SSH, export `DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1`. A leftover MSBuild server from SSH steals the runner's next build and its signing fails.

## The phone runner

A small script the owner starts in Terminal at the Mac, where the keychain is open. While that window stays open it watches a folder of request files and, for each, runs the app's build command, then installs and launches the result on the phone. The local values file says where it is installed and where its source is kept; read its `README.md` on the Mac before first use (conf format, request/status/log files, hazards). Change the runner at its source and copy it over, never on the Mac alone.

The shape this skill assumes:

```
<runner>/apps/<app>.conf      bash: BUILD (eval'd; may chain with &&), APP (the .app to install), BUNDLE
<runner>/apps/<app>.request   an agent touches it to ask for a build; the runner deletes it
<runner>/apps/<app>.status    running / ok / failed, with the time
<runner>/apps/<app>.log       the last run's output
```

- Check that it's running: the request file disappears within a few seconds (or `pgrep -fl <runner script>`). If not, ask the owner to start it.
- One conf per build kind: `apps/<app>.conf` for the phone, `apps/<app>-store.conf` for the App Store `.ipa`. The runner always installs `APP` on the phone after `BUILD`. For a store conf that install may fail ("Attempted to install a Beta profile…", or CoreDevice 4016 when the phone is asleep), and the status reads `failed`. Judge a store build by its log (`EXPORT SUCCEEDED` / `Created the package`, the `.ipa` listed), never by the status.
- Wait with a Monitor loop on `apps/<conf>.status` leaving `running` while `apps/<conf>.request` is gone.
- A command chain where a `grep` finds nothing exits non-zero; end SSH chains you depend on with `; true`, or run the follow-up separately.

## Moving code from the PC

The Mac clone's `origin` is a bundle file, so the PC never pushes anywhere:

```sh
git bundle create "$TEMP/app.bundle" main
scp "$TEMP/app.bundle" <mac>:<app>-build/app-main.bundle
ssh <mac> 'cd ~/<app>-build/repo && git fetch -q ../app-main.bundle main:refs/remotes/pc/main'
```

Before moving the Mac to `pc/main`, compare: `git diff pc/main --stat` for tracked files, and for untracked ones `git hash-object <f>` against `git rev-parse pc/main:<f>` (plain `git diff` ignores untracked files). Keep anything unexpected: `git stash push -u -m "<why, date>"`, then `git checkout -B main pc/main`. A single uncommitted PC file can go over with `scp` when it is the change being tested.

Unity apps send the exported Xcode project instead: see [unity.md](unity.md).

## Other habits

- Read text from the Mac directly over SSH; copy images to the PC scratchpad with `scp` and look at them there.
- Several images at once: make a contact sheet on the PC (PowerShell `System.Drawing` works without packages).
- `xcrun devicectl device uninstall app --device <phone UDID> <bundle>` clears a stale install (a black screen on launch).
- The phone must be unlocked for the runner's install; CoreDevice error 4016 / "unavailable" in `xcrun devicectl list devices` means it is asleep.
