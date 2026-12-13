# Store screenshots from the Simulator

Simulator screenshots come out at exactly the size App Store Connect wants: iPhone 17 Pro = 1206 × 2622 (the required medium size), iPhone 17 Pro Max = 1320 × 2868. Use the Release build. (A Unity game can render the same sizes from the editor's Game view at a custom resolution instead.)

## Tooling

A kit that has worked: a `sim.sh` (build, run, shot, drive) plus an XCUITest driver that taps in **points** (screenshot px ÷ 3) through SpringBoard: `tap X Y [N]`, `long X Y [s]`, `drag X1 Y1 X2 Y2`, `swipe …`, `wait s`, `sb <alert button>`, `shot <name>` (to `~/<app>-build/shots/`, subfolders allowed). If the local values file lists a worked example with this kit, read its script's header and copy the kit into the new app's repo rather than reinventing it, adjusting the bundle id and paths. Without one, the simplest path: the owner drives the app in Simulator on the Mac and the agent takes each shot with `xcrun simctl io <sim udid> screenshot <file>.png`; build the driver only when shots must be repeated across releases. Useful extras: loading a data backup (`DATA=<zip>`), a `keys` step for text boxes the driver can't focus, a `hold` drag that doesn't coast, and a small `fakeclock` dylib to set the app's clock and time zone.

## Recipe

1. Create dedicated simulators on the newest runtime: `xcrun simctl create "Shots 17 Pro" com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro com.apple.CoreSimulator.SimRuntime.iOS-<newest>` (and Pro Max). Boot one at a time; pass `SIM=<udid>` to the script.
2. Build the Release app for the Simulator (extensions built for `iphonesimulator` first) and install it. Build the driver once per simulator.
3. **Realistic data** without debug hooks in Release: produce the app's data file from its Debug demo seed on the PC, then copy it into the app container: `xcrun simctl get_app_container $SIM <bundle> data` + the app's data path. Before each shot terminate the app, copy the file again and relaunch, so every shot starts from the same state.
4. `xcrun simctl ui $SIM appearance dark` if the app is dark, and `xcrun simctl status_bar $SIM override --time 9:41 --dataNetwork wifi --wifiMode active --wifiBars 3 --cellularMode active --cellularBars 4 --batteryState discharging --batteryLevel 100` (`charged` draws a bolt).
5. Find positions from a first screenshot, then drive. Hard-won rules:
   - Use `drag` to scroll, not `swipe`: a swipe flings and the page keeps moving.
   - After any drag, `wait 2`–`3` before tapping, or the tap only stops the coasting scroll.
   - A drag that starts on a fixed bottom bar (Save/Cancel) scrolls nothing; start above it.
   - The driver can't type into a field it doesn't see as focused; dismiss a keyboard by tapping its Return key by coordinate.
   - A permission prompt appears once per simulator: add `sb Allow` after the tap that triggers it.
   - On the Pro Max, left-aligned and top-anchored positions stay the same in points; right-aligned items move about +38, bottom-anchored ones about +82.
6. Review every shot (contact sheet, see [mac.md](mac.md) "Other habits"), fix, then copy the final sets to a git-ignored folder in the repo and `~/Desktop/App Store screenshots/` on the Mac, named in upload order.

Scripts committed from Windows lose their executable bit: `git update-index --chmod=+x` them.

Skip shots that are slow to drive and add little (a Home Screen widget, a transient animation); Apple needs only one screenshot, ten at most.
