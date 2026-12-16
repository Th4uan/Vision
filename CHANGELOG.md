# Changelog

## 3.0.0

### macOS (experimental)

- **Vision for Mac** - the Avalonia app now also runs on Apple silicon Macs: computer cameras (including an iPhone through Continuity Camera), custom backgrounds on the GPU through CoreML, hand gestures and the teleport effects. Build it with `installer/macos/build-app.sh`.
- **Virtual camera** through the OBS Virtual Camera.
- **Global teleport shortcut** Ctrl+Option+Shift+T.
- The phone connection falls back to TCP port 5002 because AirPlay Receiver uses 5000 on macOS.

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
