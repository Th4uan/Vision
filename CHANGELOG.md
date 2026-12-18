# Changelog

## 3.2.0

Phone and computer are both at 3.2.0 again. The connection did not change, so any 3.1 or 3.2 app works with any 3.1 or 3.2 app on the other side; the phone remote needs 3.2 on both.

### Backgrounds and OBS (Windows, Linux and macOS)

- **Solid color background** - a new background tile that leaves only you in the picture on a green, blue or magenta background. In OBS, add a Chroma Key filter to the camera and you appear over your game or scene.
- **Edge smoothing** - a slider in the Background panel that softens the edges of the person mask and reduces flicker.
- **Fill the silhouette** - fills holes in the person mask, so dark clothes or a poorly lit body no longer turn see-through (on by default, adjustable in the Background panel).

### Backgrounds and OBS (Windows)

- **Spout2 output for OBS** - Settings → Streaming (OBS) sends the picture through Spout2. With the Solid color background the background is truly transparent (alpha channel), so there is no green fringe in the hair: Spout gets your real colors, not the ones mixed with the key color. Teleport effects stay visible. Requires the OBS Spout2 plugin.

### New teleport effects

- **New effect: Snap** - you crumble into dust like after Thanos's snap: the disintegration sweeps across you unevenly from one side, your body greys into ash just before it goes, and thousands of flakes in your own colors drift away on the wind. When you come back, the dust flies back in and you put yourself together again.
- **New effect: Suna Shunshin** - sand swirls up from the ground and covers you from the feet up with an uneven, wavy edge until you stand there as a sand statue. Then the statue crumbles from the top down and pours into a small pile at your feet, which sinks into the ground. When you come back, it all plays in reverse.
- **New effect: Kamui 2** - a straight horizontal line moves up from your feet to the top of your head and you disappear below it, with no rings, smoke or other extras. You come back the same way: the line rises from your feet and reveals you from the bottom up. Your size never changes.
- **New effect: Glitch** - you break up like a corrupted video signal: horizontal slices of you jump sideways, blocks of your picture go missing, get copied to the wrong place or turn into flat cyan, magenta or green squares, the colors split into red and blue copies and bright tear lines flash across. It keeps getting worse in jolts, you flicker and then you are gone. When you come back, the signal recovers the same way.
- **New effect: Hologram** - you turn into a see-through blue hologram with scrolling scan lines and a glowing outline, a bright scan bar runs down your body, the projection starts to flicker and jump, and then it falls apart line by line. When you come back, the hologram builds up line by line and turns back into you.
- **New effect: Quantum Beam** - glowing rings scan down your body, leaving a shimmer of violet sparks behind them, you brighten into pale light and then dissolve grain by grain until only a fading glow is left. When you come back, it plays in reverse.
- **New effect: Clones** - four copies of you slide out to the sides, wobble for a moment and pop one by one in random order in a flash of light, and then you pop too. When you come back, the clones appear first and merge back into you.

There are now 20 teleport effects.

### Reworked teleport effects

- **Jack Out, redone** - green code takes you over patch by patch, generally from head to toe but unevenly, so one side of you can already be code while the other is still real. The code is built from your own picture (your face and clothes show in the brightness of the characters). Once you are fully covered, it falls apart into dense digital rain. When you come back, the rain forms your code figure and you "render" back the same uneven way, from the top down.
- **Karasu Bunshin, reworked** - you are split into about 180 pieces and every crow carries one of them away: a piece darkens, turns into a crow and vanishes exactly when that crow takes off, starting from your outline and ending in the middle. Feathers fall from the places that just disappeared. When you come back, each piece reappears the moment its crow lands.
- **BAMF!, redone** - you darken and shrink for a split second, then burst into a cloud of thick, billowing smoke with a short glow inside. The smoke swirls, drifts up and breaks apart into wisps instead of just fading. New smoke colors: purple (classic), red, black, blue, green and white.
- **Sling Ring, redone** - when you leave, a portal slowly opens behind you and shows another place: mountains, desert, sea, a city at night or space (pick one in the Special effects panel). The portal closes around you: as it shrinks, everything outside the circle is gone, so you vanish together with the portal. When you come back, you appear inside the portal as it grows, standing in that other place, and then the portal dissolves around you.
- **Sling Ring: your own image** - pick any picture of yours to show inside the portal (*Choose image…* under the portal views).
- **Shunshin no Jutsu, redone** - four times as many leaves swirl around you, in front of you and behind you, and close in until they really cover you. You vanish piece by piece exactly where the leaves have covered you, then the whirl scatters. When you come back, you show up only as the leaves fly away.
- **Kawarimi no Jutsu: realistic log** - the log now stands upright and rises from the ground in the smoke. It has rough bark with deep fissures, knots, lichen and moss at the base, a sawn top with growth rings, heartwood and drying cracks, and a soft shadow on the ground.
- **New Ranger Teleport colors** - purple, cyan, orange, black, gold, silver and rainbow (the beam cycles through all colors while it flies), 13 colors in total.

### Phone (Android)

- **Remote control** - when the phone is connected, a remote panel appears under the preview: pick the teleport effect, turn the random effect on or off and press *Vanish* / *Appear* to teleport on the computer. It needs Vision 3.2 on the computer and shows up only while a custom background is turned on there. It takes a single slim row above the controls.
- **Updates in the app** - the phone checks GitHub for a new Vision version (at most once a day, can be turned off in Settings → Updates). A bar shows the new version; *Download* fetches the APK with progress and opens the Android installer. Settings also has *Check now* and *Skip this version*.
- **Zoom** - pinch the preview or use the slider above the controls.
- **Rotation** - turning the phone keeps the picture sent to the computer upright, including turning it upside down, and in landscape the controls move to a narrow column at the right edge, so your face in the middle of the preview stays uncovered.
- **One connection label** - the pill next to Settings now says who you are connected to (and whether over USB), in both orientations, instead of a separate label over the preview.
- **Heat and battery warning** - when the phone gets hot or the battery runs low while streaming, a warning appears with a *Lower quality* button that steps down the frame rate or the resolution.

### Computer: remote control from the phone

- **Phone remote** - Vision on the computer accepts commands from the phone remote (teleport, effect choice, random effect) and keeps the phone up to date with the current effect and state. Older phone apps simply don't show the remote.

### Languages (computer and phone)

- **9 new languages** - Korean, Indonesian, Vietnamese, Dutch, Slovak, Hungarian, Romanian, Traditional Chinese and Hindi, 20 languages in total. Traditional Chinese is chosen automatically on systems set to Taiwan, Hong Kong or Macau. The Windows installer is now also available in Korean, Dutch, Slovak and Hungarian.
- **Portuguese** - the newest texts were brought in line with Brazilian Portuguese, which the rest of the app already used.

### Special effects panel

- **Animated effect previews** - every effect tile now shows a small looping animation of the effect instead of an icon.
- **Random effect** - a new checkbox in the Special effects panel picks a different random effect every time you vanish; you come back with the same effect you left with. While it is on, the effect tiles are locked.

### Security and settings

- **Pairing keys in the system's secure storage** - the keys of paired phones are no longer kept in `settings.json`. On Windows they are encrypted with your Windows account (DPAPI), on macOS they go to the Keychain, on Linux to the system keyring (`secret-tool`; without it, to a file only your user can read), and on the phone to Android's secure storage, which is also left out of cloud backups. Existing pairings move over automatically on the first start, so there is nothing to pair again.
- **Settings that survive a crash** - `settings.json` is now written to a temporary file and swapped in one step, with a backup of the previous version (`settings.json.bak`). If the file gets damaged, Vision starts from the backup instead of losing all settings and pairings. The file also carries a schema version for future upgrades.

### Fixes

- **Kamui: no second silhouette** - your mirrored copy no longer shows up in one of the swirl's spiral arms; you disappear only into the vortex.

## 3.1.0

Desktop and phone now share the version number. **Update both apps** – Vision 3.1 on the phone works only with Vision 3.1 on the computer, because the connection is new and encrypted.

### Phone and computer

- **Pairing** - the computer shows a QR code and a 6-digit PIN (Phone panel → *Pair a new phone*). Scan the code or enter the PIN in the phone app once; after that the phone connects to that computer automatically. Other phones on the same network (for example in a dorm) can no longer send video to your computer.
- **Choose your computer** - when several computers run Vision on the same network, the phone lists them by name.
- **Encrypted video** - the picture travels encrypted (key exchange with ECDH, AES-GCM); a PIN is never sent over the network.
- **USB cable** - connect the phone with a cable: the computer sets everything up through the bundled `adb`, the phone connects by itself. It needs USB debugging turned on once; the phone app shows how. Works also on networks that block devices from talking to each other.
- **Automatic reconnection** - after a short Wi-Fi drop or when the cable is unplugged, the phone reconnects by itself (also switching from USB to Wi-Fi).
- **Phone status on the computer** - battery level and temperature in the status bar while the phone is the source, with a warning when the phone gets hot or the battery is low.

### Windows, Linux and macOS

- **Light and dark theme** - follows the system until you switch it with the sun / moon button on the left bar.
- **Phone panel** - pairing, paired phones (with *Remove pairing*) and the USB connection in one place.
- **Remembers the window** - size, position, maximized state and the last open panel are restored on the next start.
- **One copy at a time** - starting Vision again brings back the running window (also from the tray) instead of opening a second copy that could not use the virtual camera.
- Restyled checkboxes, sliders and scroll bars.

### Phone (Android)

- **Tap to focus**.
- **60 frames per second** on phones whose camera supports it.
- **Dark screen** while streaming (☾ button) - saves battery and keeps the phone cooler.
- **Light and dark theme**.
- Settings: automatic connection, paired computers, USB debugging guide.

### Linux

- The AppImage carries update information for AppImageUpdate / Gear Lever (`.zsync`), includes `libatomic`, AppStream metadata and correct file permissions. Vision is listed in the [AppImage catalog](https://appimage.github.io/Vision/).

### macOS (experimental)

- **Vision for Mac** - the Avalonia app now also runs on Apple silicon Macs: computer cameras (including an iPhone through Continuity Camera), custom backgrounds on the GPU through CoreML, hand gestures and the teleport effects. Build it with `installer/macos/build-app.sh`.
- **Virtual camera** through the OBS Virtual Camera.
- **Global teleport shortcut** Ctrl+Option+Shift+T.
- The phone connection falls back to TCP port 5002 because AirPlay Receiver uses 5000 on macOS.

## 3.0.0

### Linux (experimental)

- **Vision for Linux** - a native desktop app for Linux x64 (Avalonia UI) with the same features as on Windows: phone and computer cameras, custom backgrounds, all 13 teleport effects, hand gestures and 11 languages. Thanks to @M4ss1ck for the port!
- **AppImage** - one file to download and run, with .NET and all libraries included. `--setup-camera` and `--setup-firewall` set up the virtual camera and the firewall.
- **Virtual camera** through `v4l2loopback` (a camera named "Vision").
- Background removal and gestures run on the CPU, or on an NVIDIA GPU with a CUDA build.

### Windows and Linux

- **Background blur** - a new "Blur" tile in the Background panel, with a strength slider. You stay sharp, the rest of the room is blurred.
- **New Image panel**:
  - **Image correction** - automatic correction (white balance and contrast) plus brightness, contrast and white balance sliders.
  - **Auto framing** - the frame smoothly follows you, also without a custom background.
  - **Digital zoom and position** - zoom in up to 300% and move the frame horizontally and vertically.
- **System tray icon** - minimize Vision to the tray; double-click to bring it back; quick menu with Teleport and Exit.
- **Global teleport shortcut** - teleport from any app: Ctrl+Alt+T on Windows, Ctrl+Alt+Shift+T on Linux (X11).
- The app version is shown next to the name in the app's title bar.
- **Hand gesture teleport** - trigger the teleport effect with a hand gesture instead of the **T** key: peace sign, open palm or thumbs up, held for about half a second. Turn it on in the Special effects panel; off by default. Thanks to @Vaibhavsolanki1 for the contribution!
- The **Teleport** panel is now called **Special effects**.
- Gesture detection runs in the background on the GPU or CPU (same setting as background removal) and does not slow down the video.
- The app's core (video pipeline, effects, backgrounds, gestures) is now shared between Windows and Linux.

### Windows

- **Update notifications** - a system notification when a new version is available or ready to install, also when Vision is in the tray.

### Phone (Android)

- Unchanged - stays at 2.0.0 and works with both Windows and Linux.

## 2.1.1

- **Automatic updates** - the desktop app checks GitHub for a new version, downloads it in the background and installs it when you close Vision (or right away with "Install now"). The installer is verified (size and SHA-256) before running.
- **Update settings** - choose between automatic install, notify only, or no checks; "Check now" button; skip a version or hide the update bar.
- Android app unchanged and stays at 2.0.0.

## 2.1.0

- **Support link** - "Buy me a coffee" button (buycoffee.to) in the desktop Settings, plus a Support section in the README.
- **Installer** - language selection on start; updating no longer stops when Teams, Zoom or a browser is using the virtual camera (the file is replaced after a restart instead).

## 2.0.0

### Computer (Windows)

- **Computer cameras as a source** - built-in laptop cameras and USB webcams can be used alongside the phone.
- **13 teleport effects** named after their inspirations: Instant Transmission, Karasu Bunshin, Ranger Teleport (6 beam colors), Kawarimi no Jutsu, Kamui, BAMF!, Hiraishin no Jutsu, Sling Ring, Shunshin no Jutsu, Apparition, Mjölnir, Speed Force and Jack Out.
- **New interface** - custom window frame, side rail with Background, Teleport, Help and Settings panels, floating image bar (rotate left/right, mirror, reset).
- **Settings** - default mirroring per source, start with Windows, start minimized, remember last background and source, GPU/CPU for background removal.
- **11 languages** with instant switching: Polish, English, French, German, Spanish, Portuguese, Italian, Czech, Turkish, Japanese, Simplified Chinese.
- **Connection feedback** - green/red source dot in the status bar; the virtual camera pill shows *Ready* or *In use* when Teams, Zoom or another app is using it.
- When a source disconnects, the preview and the virtual camera show a black image instead of a frozen frame.
- Installer available in 10 languages.

### Phone (Android)

- **Redesigned app** - full-height preview with a floating Connect/Disconnect button.
- **Settings panel** - resolution, quality, language, quick help; close it by swiping down.
- **11 languages**, same as on the computer, with instant switching.
- **Haptic feedback** for connecting, disconnecting and other actions.
- The camera is released after disconnecting.
- Language, resolution and quality are remembered.

> Updating from 0.1: install the new versions over the old ones; settings are kept.
