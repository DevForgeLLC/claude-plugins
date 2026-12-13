# One-time setup

Walk the owner through each part that isn't done yet, checking each one with the command shown. Skip what already passes.

## Which setup

| Claude runs on | Builds run | Needs |
|---|---|---|
| Windows | on a Mac over SSH | all of this file |
| Linux | on a Mac over SSH | all of this file |
| macOS (the Mac itself) | right there | "The Mac" and "The iPhone" only; no SSH, no file moving |

## The Mac

1. **Xcode** from the Mac App Store. Open it once: accept the license, install the iOS platform it offers. Check: `xcodebuild -version`.
2. **Apple Account in Xcode:** Xcode > Settings… > Accounts > **+** > Apple Account, signed in with the account on the Apple Developer Program team.
3. **.NET apps only:** the .NET SDK the app targets, then `dotnet workload install ios`. Check: `dotnet --info` lists the ios workload. A per-user install in `~/.dotnet` works; [mac.md](mac.md) has the variables SSH needs for it.
4. **Unity apps only:** the editor that exports the Xcode project needs the **iOS Build Support** module (Unity Hub > Installs > the version > Add modules). That editor is on the PC, or on the Mac when Claude runs there; see [unity.md](unity.md).
5. **Transporter** from the Mac App Store (by Apple), for uploads.
6. **Remote builds only:** System Settings > General > Sharing > **Remote Login** on, for the owner's user. The same page shows the **Local hostname** (`<name>.local`); the SSH target is `<mac user>@<name>.local`. For long builds, stop the Mac sleeping while its display is off (System Settings > Energy, or Battery > Options).

## The iPhone

1. Connect it to the Mac by cable once, unlock it, tap **Trust**. After that it also works over the same Wi-Fi.
2. Turn on **Developer Mode**: Settings > Privacy & Security > Developer Mode, then restart the phone and confirm. The option appears only after the phone has been connected to Xcode.
3. Check on the Mac: `xcrun devicectl list devices` shows the phone as `available (paired)`. Its identifier there is the `<phone UDID>`.

## The PC (Windows or Linux)

Claude Code on Windows already needs Git for Windows; its Git Bash provides `ssh`, `scp`, `tar` and `git`, which is all this skill uses. Windows 10 and 11 also have OpenSSH built in (`ssh -V` in PowerShell; if missing: Settings > System > Optional features > Add > **OpenSSH Client**). Linux: install `openssh-client` and `git` from the distribution's packages.

1. **A key:** `ssh-keygen -t ed25519` and accept the defaults. Leave the passphrase empty, or load the key into `ssh-agent`: Claude connects with `BatchMode=yes` and can't type a passphrase.
2. **Put the key on the Mac** (it asks for the Mac password once; the owner types it, never Claude):
   - Linux: `ssh-copy-id <mac user>@<name>.local`
   - Windows PowerShell (there is no `ssh-copy-id`):
     ```powershell
     Get-Content $env:USERPROFILE\.ssh\id_ed25519.pub | ssh <mac user>@<name>.local "mkdir -p ~/.ssh && chmod 700 ~/.ssh && cat >> ~/.ssh/authorized_keys && chmod 600 ~/.ssh/authorized_keys"
     ```
3. **Check:** `ssh -o BatchMode=yes <mac user>@<name>.local true` returns with no prompt.
4. If `<name>.local` doesn't resolve (some Linux setups lack mDNS, some networks block it), use the Mac's IP address and give it a fixed address in the router.
5. Optional: a short alias in `~/.ssh/config` on the PC, so `<mac>` can be just `mac`:
   ```
   Host mac
     HostName <name>.local
     User <mac user>
   ```

## The phone runner (remote builds only)

Signing needs the Mac's login keychain, which SSH can't use. The runner fills that gap: see [mac.md](mac.md) "The phone runner" to install it. When Claude runs on the Mac itself it signs directly and needs no runner.

## The Apple Developer account

A paid Apple Developer Program membership (individual or organization) for TestFlight and the App Store. The Team ID is on developer.apple.com > Account > Membership details.
