# Vision
[![Downloads](https://img.shields.io/github/downloads/adamosmanski/Vision/total)](https://github.com/adamosmanski/Vision/releases)
[![Release](https://img.shields.io/github/v/release/adamosmanski/Vision?include_prereleases)](https://github.com/adamosmanski/Vision/releases)
[![License](https://img.shields.io/github/license/adamosmanski/Vision)](LICENSE)
[![buycoffee.to](https://img.shields.io/badge/buycoffee.to-%E2%98%95-FFDD00)](https://buycoffee.to/laos144)


**English** | [Polski](README.pl.md)

Turn your Android phone - or any webcam - into a smarter camera for your Windows or Linux PC (Linux support is experimental), with custom backgrounds and 15 teleport effects.

Vision streams video from your phone's camera over Wi-Fi to your computer, where it appears as a regular webcam ("DirectShow Softcam" on Windows, a `v4l2loopback` camera named "Vision" on Linux) in Teams, Zoom, Discord, OBS, or any browser.

## Features

- **Phone as a webcam** - use the front or rear camera, choose the resolution (480p, 720p, 1080p) and image quality.
- **Computer cameras too** - built-in laptop cameras and USB webcams work as a video source as well.
- **Automatic connection** - your phone discovers your computer on the local network, no IP address needed.
- **Virtual camera** - video is available to any application that supports DirectShow cameras (Windows) or `v4l2loopback` (Linux). On Windows the app shows whether Teams, Zoom or another app is currently using it; on Linux the status shows whether the virtual camera device is ready, missing or failed.
- **Custom backgrounds** - use an image or a looping video instead of your real background. Person segmentation runs on the GPU (DirectML on Windows, optional CUDA on Linux) or on the CPU.
- **Teleportation** - disappear and reappear with one of 15 effects inspired by anime, comics and films (press **T**).
- **Gesture trigger** - optionally teleport with a hand gesture instead of a key: peace sign ✌️, open palm 🖐️ or thumbs up 👍, held for about half a second. Off by default.
- **Automatic updates** - the Windows app downloads new versions in the background and installs them when you close it.
- **11 languages** - Polish, English, French, German, Spanish, Portuguese, Italian, Czech, Turkish, Japanese and Simplified Chinese, switchable without restarting.

### Teleport effects

| Effect | Inspired by |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (6 beam colors) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| BAMF! | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |
| Rinnegan | Naruto |
| Izanagi | Naruto |

## Requirements

| | Minimum |
|---|---|
| Computer (Windows) | Windows 10 or 11, 64-bit |
| Computer (Linux, experimental) | Linux x64 (X11, or Wayland through XWayland), .NET SDK 10.0.403 or newer (see `global.json`) |
| Phone | Android 6.0 or later, with a camera |
| Network | Phone and computer on the same local network (Wi-Fi or Ethernet + Wi-Fi) |
| Custom backgrounds (Windows) | A graphics card supporting DirectX 12 is recommended |
| Custom backgrounds (Linux) | CPU by default; optional CUDA build or NVIDIA CUDA runtime for GPU inference |
| Virtual camera (Linux) | `v4l2loopback` kernel module (see [Linux virtual camera](#linux-virtual-camera)) |

## Installation

### Computer (Windows)

1. Download `Vision-Setup-<version>.exe` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Run the installer. Windows may display a SmartScreen warning because the installer is not signed with a code-signing certificate — select **More info → Run anyway**.
3. The installer registers the virtual camera and adds firewall rules for **private** networks (TCP port 5000 and UDP port 5001).

#### Updates

Starting with version 2.1.1, Vision updates itself. Shortly after launch (and then at most once a day) it checks the [Releases](https://github.com/adamosmanski/Vision/releases) page. When a new version is available, a bar appears above the status bar and the installer is downloaded in the background. It is installed when you close Vision, or right away with **Install now** - Vision then restarts on its own. Windows asks for administrator permission each time, because the installer registers the virtual camera.

Before running, every downloaded installer is checked against the size and SHA-256 published on GitHub. In **Settings → Updates** you can choose *Download and install automatically*, *Notify me only* or *Don't check for updates*, and check manually with **Check now**.

Versions 2.1.0 and older cannot update themselves - install the latest version manually once.

### Computer (Linux, experimental)

1. Download `Vision-<version>-x86_64.AppImage` from the [Releases](https://github.com/adamosmanski/Vision/releases) page.
2. Make it executable and set up the virtual camera and the firewall (once; asks for your password):
   ```bash
   chmod +x Vision-<version>-x86_64.AppImage
   ./Vision-<version>-x86_64.AppImage --setup-camera
   ./Vision-<version>-x86_64.AppImage --setup-firewall
   ```
3. Start Vision by double-clicking the file or with `./Vision-<version>-x86_64.AppImage`.

The AppImage includes .NET and all libraries, so nothing else needs to be installed. "Start with the system" works with the AppImage too - keep the file in one place (for example `~/Applications`). Automatic updates are available only on Windows - on Linux, download new versions from the Releases page. You can also build from source (see [Linux build and run](#linux-build-and-run)). More about the virtual camera in [Linux virtual camera](#linux-virtual-camera).

### Phone

1. Download `Vision-<version>.apk` from the [Releases](https://github.com/adamosmanski/Vision/releases) page directly to your phone.
2. Open the file and allow installation from this source when prompted by Android.

## Usage

1. Launch **Vision** on your computer.
2. Choose the video source in the top bar: **Phone (Wi-Fi)** or one of your computer's cameras.
3. For the phone: launch **Vision** on the phone and tap **Connect to computer**. Allow camera access when prompted.
4. In Teams, Zoom, Discord or another application, select **DirectShow Softcam** (Windows) or **Vision** (Linux) as your camera.

On the computer:

- The floating bar under the preview rotates (left/right), mirrors and resets the image sent to the virtual camera.
- **Background** opens the background library. **Add background…** copies an image or video to `%AppData%\Vision\Backgrounds` on Windows or `~/.config/Vision/Backgrounds` on Linux.
- **Special effects** lets you pick the teleport effect (and the beam color for Ranger Teleport). **T** triggers it. With a custom background you vanish into it; with **No background** or **Blur**, click **Capture empty room** there first and step out of the frame during the 3-second countdown: Vision keeps that picture of the room per video source (in the `Rooms` folder next to the settings) and shows it, blurred for **Blur**, where you were. The background removal model only runs during the effect with **No background**. Capture the room again after rotating, mirroring or reframing the picture. You can also turn on **Trigger with hand gesture** there and choose the gesture.
- **Settings** - default mirroring per source, start with the system, start minimized, remember the last background and source, GPU/CPU for background removal, the language and updates (Windows).
- The dot in the status bar is green while the source is connected; the pill in the top right corner shows whether the virtual camera is ready, missing or has an error (Windows also shows when it is in use).

On the phone, resolution, quality and language are in **Settings** (gear icon). Swipe the panel down to close it.

The preview window displays exactly what other people see. When the source disconnects, the virtual camera shows a black image instead of a frozen frame.

## Linux port (experimental)

> **Experimental:** Linux support is new in Vision 3.0 and may have rough edges. Please report issues.

The Linux desktop host is a first-class Avalonia UI application sharing the portable pipeline with the Windows WPF host. The Android app and the wire protocol are unchanged, so the stock APK and `tools/Vision.TestSender` work against the Linux host with no phone-side changes.

What differs from Windows:

- **UI shell**: Avalonia 11 (shared UI in `src/Vision.Desktop.Avalonia`, Linux head in `src/Vision.Desktop.Linux`) instead of WPF; custom title bar instead of `WindowChrome`; bundled Inter font with Noto Color Emoji fallback and vector SVG icons instead of Segoe Fluent Icons/MDL2 and Segoe UI Emoji; Avalonia `StorageProvider` file picker instead of `OpenFileDialog`. The shell runs on X11 and on Wayland desktops through XWayland.
- **Shared core**: `src/Vision.Desktop.Core` (`net10.0`) contains the wire receiver/discovery, JPEG/ORB frame pipeline, backgrounds, all 15 teleport styles, hand gestures, matting, localization, settings and the shared view model. The WPF project (`src/Vision.Desktop.Windows`) builds the Windows host with DirectShow and DirectML.
- **Virtual camera**: `v4l2loopback` `/dev/videoN` device with `card_label="Vision"`, written as YUYV (1280x720, 30 fps) from BGR24 frames using V4L2 `S_FMT` + `write(2)`. A missing device or a non-loopback/wrong-permission device is reported clearly in the top-right status pill. `VISION_V4L2_DEVICE=/dev/videoN` overrides auto-discovery. The Windows `scIsConnected` in-use indicator is removed on Linux because `v4l2loopback` does not expose a reliable client count.
- **Local cameras**: OpenCV `VideoCapture(index, VideoCaptureAPIs.V4L2)` with enumeration from `/sys/class/video4linux`, excluding the virtual "Vision" device and Softcam nodes as well as metadata nodes (`index != 0`). OpenCV returns BGR24, which the pipeline consumes through `FramePipeline.SubmitBgr`.
- **Matting GPU/CPU**: ONNX Runtime CPU is the default Linux package. The **Graphics card** setting tries the CUDA execution provider (`Microsoft.ML.OnnxRuntime.Gpu` build with `-p:UseOnnxCuda=true`) and falls back to CPU when CUDA is not present; the status line shows which one is active (`GPU` or `CPU`).
- **Start with system**: writes `~/.config/autostart/vision.desktop` (XDG autostart) with `Exec` pointing at the running app, instead of the Windows `HKCU\...\Run` registry key.
- **Settings and backgrounds**: `~/.config/Vision/settings.json` and `~/.config/Vision/Backgrounds` (via `SpecialFolder.ApplicationData`).
- **Firewall**: open TCP 5000 (frames) and UDP 5001 (discovery) through ufw or firewalld; Windows installer does this automatically.

## Linux build and run

Requires the .NET SDK 10.0.403 or newer; `global.json` requests `10.0.403` with `rollForward: latestFeature`. The Linux solution excludes `Vision.Mobile` (the MAUI Android workload is not required) and the Windows WPF project.

```bash
dotnet build Vision.Linux.slnx
dotnet test tests/Vision.Protocol.Tests/Vision.Protocol.Tests.csproj
dotnet test tests/Vision.Desktop.Core.Tests/Vision.Desktop.Core.Tests.csproj
dotnet run --project src/Vision.Desktop.Linux
```

Run the folder picker/background dialog with a desktop portal or GTK file chooser available (Avalonia `StorageProvider`); on minimal window managers install `xdg-desktop-portal` and a compatible backend.

Optional CUDA matting build (uses `Microsoft.ML.OnnxRuntime.Gpu` instead of the CPU package and tries CUDA first):

```bash
dotnet build src/Vision.Desktop.Linux/Vision.Desktop.Linux.csproj -p:UseOnnxCuda=true
```

If CUDA is unavailable at runtime, Vision shows `CPU` in the status line and keeps working.

Headless verification does not need a GUI, a camera or a desktop session. It opens the real TCP receiver on an ephemeral loopback port, sends a JPEG using the same `FrameWriter` protocol as `tools/Vision.TestSender`, runs JPEG decode -> 1280x720 compose -> RVM matting -> background composite -> teleport effect, and writes 1280x720 PNGs: the given path halfway through the teleport, plus `-idle` and `-hidden` siblings from before it and while you are gone. `--background none --room <image>` checks **No background**: idle frames pass through untouched (the output reports whether matting ran while idle) and the teleport shows the given empty room image:

```bash
# any test image works; --background is optional (defaults to the built-in black background)
dotnet run --project src/Vision.Desktop.Linux -- \
  --headless-verify /tmp/test.jpg /tmp/vision-out.png \
  --background /tmp/background.png --teleport blink

# No background, teleporting over a picture of the empty room
dotnet run --project src/Vision.Desktop.Linux -- \
  --headless-verify /tmp/test.jpg /tmp/vision-none.png \
  --background none --room /tmp/room.png
```

Add `--gpu` to exercise the GPU/CPU fallback path. A synthetic JPEG and background can be created with ffmpeg:

```bash
ffmpeg -f lavfi -i testsrc=size=640x480 -frames:v 1 /tmp/test.jpg
ffmpeg -f lavfi -i color=c=0x1E8CB4:s=1280x720 -frames:v 1 /tmp/background.png
```

## Linux virtual camera

The Linux virtual camera is a `v4l2loopback` device whose card label is `Vision`. The app discovers it by reading `/sys/class/video4linux/video*/name`; the default device after the script below is `/dev/video10`.

Run the setup script as your normal user with `sudo` (the script installs packages, writes `/etc/modprobe.d/vision-v4l2loopback.conf`, loads the module and prints `v4l2-ctl --list-devices`):

```bash
sudo scripts/linux/setup-v4l2loopback.sh
```

Or do the steps manually (Ubuntu/Debian example):

```bash
sudo apt install v4l2loopback-dkms v4l2loopback-utils v4l-utils
echo 'options v4l2loopback video_nr=10 card_label="Vision" exclusive_caps=0' | \
  sudo tee /etc/modprobe.d/vision-v4l2loopback.conf
sudo modprobe v4l2loopback
v4l2-ctl --list-devices
```

To load it only for the current boot without a config file:

```bash
sudo modprobe v4l2loopback video_nr=10 card_label="Vision" exclusive_caps=0
```

**Secure Boot**: the DKMS-built `v4l2loopback` module must be signed for the kernel to load it. On Ubuntu/Mint, enroll the machine MOK when prompted by `v4l2loopback-dkms` (or run `sudo update-secureboot-policy --enroll-key` / `sudo mokutil --import /var/lib/shim-signed/mok/MOK.der`, then reboot and confirm in the blue MOK manager). Verify the load with `lsmod | grep v4l2loopback` and `modinfo v4l2loopback | grep -E 'signer|vermagic'`. If `modprobe` fails with "Key was rejected by service", the module is not enrolled/signed for Secure Boot.

Check permissions and the device label:

```bash
ls -l /dev/video10
cat /sys/class/video4linux/video10/name
groups "$USER"    # add yourself to the video group if needed: sudo usermod -aG video "$USER"
```

After logging out/in (or starting a new login session), run Vision; the top-right pill should say "Virtual camera ready". While Vision is streaming, verify that another application can capture it:

```bash
v4l2-ctl --list-devices
ffplay -f v4l2 -i /dev/video10
# or: ffmpeg -f v4l2 -i /dev/video10 -frames:v 1 /tmp/capture.png
```

If the device has a different name, point Vision at it explicitly:

```bash
VISION_V4L2_DEVICE=/dev/video10 dotnet run --project src/Vision.Desktop.Linux
```

## Linux firewall

Allow the phone protocol ports (TCP 5000 for JPEG frames, UDP 5001 for broadcast discovery). The helper script detects an active ufw or firewalld:

```bash
sudo scripts/linux/configure-firewall.sh
```

Manual ufw commands:

```bash
sudo ufw allow 5000/tcp
sudo ufw allow 5001/udp
sudo ufw status
```

Manual firewalld commands:

```bash
sudo firewall-cmd --permanent --add-port=5000/tcp
sudo firewall-cmd --permanent --add-port=5001/udp
sudo firewall-cmd --reload
sudo firewall-cmd --list-ports
```

## macOS port (experimental)

> **Experimental:** Apple silicon (arm64), macOS 13 or newer. The app is ad-hoc signed, not notarized.

The macOS head (`src/Vision.Desktop.MacOS`) runs the same Avalonia UI as Linux, with AVFoundation cameras, a Carbon ⌃⌥⇧T global shortcut and a per-user LaunchAgent for **Start with system** (`src/Vision.Desktop.MacOS.Platform`).

- **Virtual camera**: Vision pushes its output into the sink stream of a CoreMediaIO camera extension. Its own extension ("Vision", `native/macos`) can only be activated from an app signed with a paid Apple Developer account, so in practice Vision uses **OBS Virtual Camera**: install [OBS Studio](https://obsproject.com), click **Start Virtual Camera** once so macOS activates its extension, then quit OBS. Vision looks for the camera only at startup, so restart Vision after installing OBS and starting its virtual camera. In Zoom, Teams, Discord or FaceTime choose "OBS Virtual Camera".
- **Phone port**: the AirPlay Receiver holds TCP 5000, so Vision listens on the next free port (usually TCP 5001; TCP and UDP ports are separate, so it does not clash with discovery) and announces it through discovery on UDP 5001; the status bar shows the port. On macOS 15 the first discovery from the phone asks for **Local Network** access.
- **Permissions**: the computer camera needs System Settings → Privacy & Security → **Camera**. macOS ties these grants (Camera and Local Network) to the app's code signature, and an ad-hoc signature changes with every build, so each rebuilt Vision.app asks again.
- **Settings and backgrounds**: `~/Library/Application Support/Vision`.

Build, test and run from source (.NET 10 SDK and the Command Line Tools, no Xcode needed):

```bash
dotnet build Vision.MacOS.slnx
dotnet test Vision.MacOS.slnx
dotnet run --project src/Vision.Desktop.MacOS
```

Build the app bundle (optionally a disk image) into `artifacts/macos/`:

```bash
bash scripts/macos/build-app.sh          # artifacts/macos/Vision.app
bash scripts/macos/build-app.sh --dmg    # also artifacts/macos/Vision-<version>-arm64.dmg
```

To share the app as a zip, create it with `ditto`, which keeps the code signature that lives in extended attributes of the non-Mach-O files in `Contents/MacOS`. A plain `zip` drops those attributes and the unpacked app reports "Vision is damaged":

```bash
ditto -c -k --keepParent artifacts/macos/Vision.app Vision-arm64.zip
```

A copy of Vision.app that was downloaded (or copied from the DMG on another Mac) is quarantined, and Gatekeeper refuses ad-hoc signed apps ("Vision is damaged" or "cannot be verified"). Remove the quarantine flag after copying it to Applications:

```bash
xattr -dr com.apple.quarantine /Applications/Vision.app
```

Test without a phone: `Vision.TestSender` takes the port as an optional third argument.

```bash
dotnet run --project tools/Vision.TestSender -- 127.0.0.1 /path/to/image.jpg <port shown in the status bar>
```

## Troubleshooting

### Windows

**Phone cannot find the computer**
- Both devices must be on the same network. Guest networks on routers often block communication between connected devices.
- In Windows, the network must be set to **Private** (*Settings → Network & Internet → Network properties*), because the firewall rules apply only to private networks.
- Make sure Vision is running on your computer and **Phone (Wi-Fi)** is selected as the source — the status bar should display "Waiting for phone".

**Computer camera shows "used by another app"**
- A camera can be used by only one application at a time. Turn it off in Teams/Zoom and choose **DirectShow Softcam** there instead.
- If there is no image at all, allow desktop apps to use the camera in *Settings → Privacy & security → Camera*.

**Application cannot detect the "DirectShow Softcam" camera**
- Close the application (for example, also exit Discord from the system tray) and launch it again — the camera list is loaded at startup.
- 32-bit applications cannot detect the 64-bit virtual camera.

### Linux

**Virtual camera pill says "Virtual camera missing"**
- Load `v4l2loopback` with `card_label="Vision"`: `sudo scripts/linux/setup-v4l2loopback.sh` or the manual commands above.
- Check `v4l2-ctl --list-devices` and `cat /sys/class/video4linux/video*/name`. If another process changed the label, use `VISION_V4L2_DEVICE=/dev/videoN`.
- Check `ls -l /dev/videoN` and `groups "$USER"`; add your user to `video` with `sudo usermod -aG video "$USER"` and log in again.
- On Secure Boot systems, sign and enroll the DKMS module (see [Linux virtual camera](#linux-virtual-camera)).
- The status pill shows the specific driver/permission error when the device exists but is not a `v4l2loopback` device or cannot be opened.

**Phone cannot find or connect to the Linux host**
- Open the firewall ports listed in [Linux firewall](#linux-firewall).
- Both devices must be on the same local subnet; guest Wi-Fi and client isolation block discovery broadcast.
- Confirm Vision is running and shows **Phone (Wi-Fi)**. Test frames without a phone:
  ```bash
  dotnet run --project tools/Vision.TestSender -- <host-ip> /path/to/test.jpg
  ```
  The status bar should change to "Connected to ..." and the preview should update. The protocol and header are unchanged from Windows.

**Local camera does not appear or says "couldn't open the camera"**
- The app runs `find /sys/class/video4linux/video*/name` style enumeration and excludes the "Vision" virtual device, Softcam nodes and metadata nodes (`index != 0`). Check with `v4l2-ctl --list-devices`.
- Make sure your user can read the camera device (`video` group) and that another app is not using it.
- If the camera list is stale after plugging a webcam, click the refresh button in the top bar.

**GPU setting but status says "Model ready (CPU)"**
- The Linux default package is CPU-only. Build with `-p:UseOnnxCuda=true` to use `Microsoft.ML.OnnxRuntime.Gpu`, and ensure the NVIDIA CUDA runtime libraries are available (`nvidia-smi`). If the CUDA provider cannot be initialized, Vision falls back to CPU gracefully and reports `CPU`.

**Wayland session**
- Avalonia 11 on Linux uses the X11 backend; on Wayland desktops it runs through XWayland. Ensure `xwayland` is installed/enabled (standard on GNOME, KDE Plasma, Xfce/Wayland sessions) and `DISPLAY` is set.

**Fonts/emoji**
- The UI bundles Inter. Install `fonts-noto-color-emoji` if your distribution does not ship it; teleport icons are vector paths and do not depend on an emoji font, but the coffee support label uses the emoji fallback.

**Stuttering or freezes**
- Use a 5 GHz Wi-Fi network or connect your computer to the router via Ethernet.
- Lower the resolution or image quality on your phone.
- Disable battery optimization restrictions for Vision in your phone's battery settings.

**Update is not installed**
- Windows asks for administrator permission (UAC) before installing. If you select **No**, the update is postponed - the bar returns the next time you start Vision.
- Check that **Settings → Updates** is not set to *Don't check for updates* and that the version was not skipped. **Check now** ignores skipped versions.

**Video freezes when the phone screen turns off**
- Android stops the camera when the application moves to the background. Vision prevents the screen from turning off automatically, but manually locking your phone will interrupt streaming.

## Building from source

Requirements (Windows): Visual Studio 2026 with the **.NET desktop development** and **.NET Multi-platform App UI development (MAUI)** workloads, along with the Android SDK. The .NET SDK version is specified in `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

On Linux use `Vision.Linux.slnx` as shown in [Linux build and run](#linux-build-and-run).

The Windows virtual camera requires one-time Softcam registration (run as administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Building a release

```powershell
dotnet publish src/Vision.Desktop.Windows -c Release -r win-x64 --self-contained true -o artifacts/pc
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DAppVersion=<version> installer\vision.iss
```

The installer is saved as `artifacts/Vision-Setup-<version>.exe`. The desktop version is set in `Directory.Build.props`; the Android version in `src/Vision.Mobile/Vision.Mobile.csproj`.

For automatic updates to find a new version, the GitHub release must contain a file named exactly `Vision-Setup-<version>.exe` and must not be marked as a pre-release.

Linux AppImage (on Linux or in WSL, with the .NET 10 SDK and `curl`):

```bash
bash scripts/linux/build-appimage.sh <version>
```

The AppImage is saved as `artifacts/Vision-<version>-x86_64.AppImage`. The script downloads `appimagetool` on first use.

### Repository structure

```
src/
  Vision.Protocol/        shared protocol for phone and computer (frames, discovery, ports)
  Vision.Desktop.Core/    portable pipeline for desktop hosts (networking, video, effects, backgrounds, matting, localization, settings, Linux V4L2/V4L2loopback helpers)
  Vision.Desktop.Windows/ Windows application (WPF, MVVM): WinRT cameras, DirectShow softcam, DirectML matting
  Vision.Desktop.Avalonia/ shared Avalonia UI for the Linux and macOS hosts (main window, themes, tray, preview)
  Vision.Desktop.Linux/   Linux application head: V4L2 cameras, v4l2loopback softcam, X11 hotkey, XDG autostart
  Vision.Desktop.MacOS/   macOS application head (composition root, Vision.app via scripts/macos/build-app.sh)
  Vision.Desktop.MacOS.Platform/ macOS services: AVFoundation cameras, CoreMediaIO virtual camera sink, Carbon hotkey, LaunchAgent
  Vision.Mobile/          Android application (.NET MAUI, CameraX): camera capture and video streaming
tests/                    unit tests (protocol and desktop core/headless pipeline)
tools/                    developer tools (e.g. Vision.TestSender: sends test video without a phone)
third_party/              third-party libraries bundled with the Windows application
installer/                Windows installer script
scripts/linux/            Linux setup helpers (v4l2loopback, firewall)
scripts/macos/            macOS app bundle and disk image build
packaging/                Linux AppImage and macOS bundle metadata (Info.plist, entitlements)
native/macos/             Vision CoreMediaIO camera extension (needs a paid Apple Developer account to activate)
```

### How it works

```
Phone (CameraX) → JPEG → TCP :5000 → FrameReceiver → FramePipeline → Softcam / v4l2loopback → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: rotation, mirroring, 1280×720 framing
                                                         └ BackgroundCompositor: person mask (RVM), background, teleportation
```

The phone discovers the computer by broadcasting a UDP request on port 5001. The computer responds with its port number and name.

## Support

Vision is free and open source. If it's useful to you, you can buy me a coffee:

<a href="https://buycoffee.to/laos144" target="_blank"><img src="https://buycoffee.to/static/img/share/share-button-primary--pl.png" width="234" alt="Buy me a coffee on buycoffee.to"></a>

## License

Vision is distributed under the [GNU GPL v3.0](LICENSE) license.

The project uses libraries and models created by other authors — see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for details.
