# Vision camera extension (macOS)

Vision's own CoreMediaIO camera extension. It adds a camera named **Vision** that Zoom,
FaceTime, browsers and other camera apps can pick, showing the frames the Vision app produces.

> **Status: builds and signs, but has never been activated.** Without a paid Apple Developer
> account it only runs on a machine with weakened security (see
> [Dev-only install](#dev-only-install)). The Vision app already prefers this camera when it is
> active and otherwise falls back to the signed **OBS Virtual Camera** extension. Both extensions
> take frames the same way, so nothing on the C# side changes once this one can be activated.

```
native/macos/
├── build.sh                          builds + signs everything into build/ (gitignored)
├── VisionCameraExtension/
│   ├── contract.json                 UIDs/format for the C# side (checked against the Swift constants)
│   ├── Info.plist.in, Entitlements.plist.in
│   └── Sources/
│       ├── VisionCameraContract.swift   device/stream UIDs, 1280x720 @ 30 fps, BGRA
│       ├── FrameRouter.swift            client counts, forward-or-placeholder rules (pure logic)
│       ├── VisionDeviceSource.swift     the "Vision" device: sink → source forwarding, timers
│       ├── VisionStream.swift           one CMIO stream (used for both source and sink)
│       ├── PlaceholderFrame.swift       frame shown while the Vision app isn't writing frames
│       ├── VisionProviderSource.swift   CMIO provider
│       └── main.swift
├── VisionCameraInstaller/            host app that activates/deactivates the extension
│   ├── Info.plist.in, Entitlements.plist.in
│   └── Sources/main.swift
└── Tests/ExtensionChecks.swift       FrameRouter + contract checks, run by build.sh
```

## Architecture

```
 Vision app (C#)                     Vision camera extension                 Zoom / FaceTime / …
 CMIO sink-stream client  ──frames──▶ sink stream ─▶ FrameRouter ─▶ source stream ──▶ AVCaptureDevice "Vision"
                                                         ▲
                                         placeholder ────┘ (no sink frames for 0.5 s, or no sink at all)
```

The device has two streams, the same layout as OBS's `mac-virtualcam` camera extension:

- **Source** (index 0): the normal camera stream that apps read.
- **Sink** (index 1): an output stream the Vision app writes into. A camera extension runs as
  its own sandboxed process that the system launches, so the Vision app can't call into it
  directly. The sink stream gives it a supported way to hand over frames.

CoreMediaIO has no callback for "the sink has a buffer", so while a sink client is streaming the
extension polls it at 3× the frame rate (as OBS does) and forwards each buffer to the source, but
only when someone is reading. The sink queue is one buffer deep, so the writer drops frames rather
than building up latency. `FrameRouter` counts started source streams (readers) and sink streams
(writers). When there are readers but no fresh sink frames, a 30 fps timer sends a static
placeholder ("Vision" over "Waiting for the Vision app…"), so apps never show a frozen frame.

## Contract for the C# sink client

Source of truth: [`VisionCameraExtension/contract.json`](VisionCameraExtension/contract.json),
which `build.sh` checks against `VisionCameraContract.swift`.

| Field | Value |
|---|---|
| Device name | `Vision` |
| Device UID (`kCMIODevicePropertyDeviceUID`) | `27BE6D1F-1227-4A4B-9CD9-B3324810BAF7` |
| Source stream UID / index | `B7867472-E155-4E1B-ACFD-043C3C725928` / 0 |
| Sink stream UID / index | `DA55B9A9-EFD4-4131-B236-8CE6781832DE` / 1 |
| Size, rate | 1280×720, 30 fps |
| Pixel format | `kCVPixelFormatType_32BGRA` (`'BGRA'`, 1111970369) |

The client flow is the same one OBS's plugin uses against its own extension:

1. List `kCMIOHardwarePropertyDevices` and pick the device whose `kCMIODevicePropertyDeviceUID`
   equals the device UID. Compare case-insensitively, as a UUID.
2. Read `kCMIODevicePropertyStreams`. The sink is the **second** stream (index 1). CMIO can't
   query stream UIDs directly. The UIDs are fixed so the layout stays stable and documented.
3. `CMIOStreamCopyBufferQueue(sink)`, then `CMIODeviceStartStream(device, sink)`.
4. For each frame, enqueue a `CMSampleBuffer` wrapping an IOSurface-backed 1280×720 BGRA
   `CVPixelBuffer`, with its presentation timestamp taken from `CMClockGetHostTimeClock()`. The
   extension forwards that timestamp to readers unchanged.
5. `CMIODeviceStopStream` when done. Readers get the placeholder within 0.5 s.

Why BGRA: OBS's extension advertises 32BGRA too, so one C# code path serves both targets. Vision's
pipeline is BGR24 (`OutputFormat`), and turning BGR24 into BGRA only means adding an alpha byte.
NV12/2vuy would halve the bandwidth but need a colour-space conversion in C#. Camera clients
accept BGRA directly.

## Build

```sh
bash native/macos/build.sh
```

This needs only the Command Line Tools (`swiftc`, `codesign`, `plutil`). The script:

1. Compiles and runs `Tests/ExtensionChecks.swift`, which covers the FrameRouter rules and checks
   that contract.json matches the Swift constants.
2. Compiles both executables for `arm64-apple-macos13` with `-warnings-as-errors`.
3. Fills in the Info.plists and entitlements from the `*.plist.in` templates.
4. Signs inside-out with the hardened runtime.

Output: `native/macos/build/VisionCameraInstaller.app`, with the extension at
`Contents/Library/SystemExtensions/io.github.th4uan.vision.installer.camera-extension.systemextension`.

All bundle ids come from `BUNDLE_ID_PREFIX` in `build.sh`:

| Bundle | Id | Entitlements |
|---|---|---|
| Installer (containing app) | `io.github.th4uan.vision.installer` | `com.apple.developer.system-extension.install` |
| Camera extension | `io.github.th4uan.vision.installer.camera-extension` | `com.apple.security.app-sandbox`, `com.apple.security.application-groups` = [`<TEAMID.>` + extension id] |

`CMIOExtensionMachServiceName` equals the app group because a sandboxed CMIO extension may only
publish a Mach service inside one of its app groups. This is the same rule Apple's template and
OBS follow with `$(TeamIdentifierPrefix)$(PRODUCT_BUNDLE_IDENTIFIER)`. Ad-hoc builds have no team,
so the prefix is empty.

## Dev-only install

> **⚠ Security warning:** these steps turn off System Integrity Protection and Apple Mobile File
> Integrity (AMFI) for the **whole machine**. With them off, any program can run with any
> entitlement and change protected parts of the system. Only do this on a dedicated test Mac or
> VM, never on a machine with real data, and undo it when you're done. None of this is needed
> once a paid account signs the build.

Why it's needed: `com.apple.developer.system-extension.install` is a restricted entitlement. On a
stock system, AMFI kills an ad-hoc binary that claims it without a provisioning profile at launch.
This was confirmed on the build machine: the built installer exits with `Killed: 9`, and the same
binary re-signed without the entitlement runs normally. The steps below have **not** been tried.
They are the commonly documented route for unsigned system extensions:

1. Boot into Recovery and run `csrutil disable` in Terminal. On Apple silicon this also puts the
   startup disk into *Permissive Security*, which custom boot-args need.
2. Back in macOS: `sudo nvram boot-args="amfi_get_out_of_my_way=1"`, then reboot.
3. `systemextensionsctl developer on`. This allows activation from outside `/Applications` and
   skips notarization checks.
4. `bash native/macos/build.sh`, then
   `cp -R native/macos/build/VisionCameraInstaller.app /Applications/`.
5. `/Applications/VisionCameraInstaller.app/Contents/MacOS/VisionCameraInstaller --install`, then
   approve it in *System Settings › General › Login Items & Extensions › Camera Extensions*.
6. Check it with `systemextensionsctl list`. "Vision" should now appear in camera pickers.

To undo: run the installer with `--uninstall`, then `systemextensionsctl developer off` and
`sudo nvram -d boot-args`. Finally, in Recovery, run `csrutil enable` and restore *Full Security*.

## With a paid Apple Developer account

Nothing in the Swift code changes. The signing inputs change:

1. **Certificate:** create a *Developer ID Application* certificate and put it in the login
   keychain.
2. **App ids:** register `io.github.th4uan.vision.installer` with the *System Extension*
   capability. Register `io.github.th4uan.vision.installer.camera-extension` too, and give it
   *App Groups* if you also give it a profile.
3. **Provisioning profile:** create a *Developer ID* profile for the installer app id. It is what
   allows the restricted `system-extension.install` entitlement. A profile for the extension is
   optional.
4. **Build:**
   ```sh
   SIGNING_IDENTITY="Developer ID Application: <Name> (<TEAMID>)" TEAM_ID=<TEAMID> \
   HOST_PROFILE=~/Downloads/VisionCameraInstaller.provisionprofile \
   [EXTENSION_PROFILE=~/Downloads/VisionCameraExtension.provisionprofile] \
   bash native/macos/build.sh
   ```
   With these set, `build.sh`:
   - prefixes the app group and Mach service with `<TEAMID>.`
   - embeds each profile as `embedded.provisionprofile`
   - adds the matching `com.apple.application-identifier` and
     `com.apple.developer.team-identifier` entitlements
   - signs with a secure timestamp (the hardened runtime is already on)
5. **Notarize:**
   ```sh
   ditto -c -k --keepParent native/macos/build/VisionCameraInstaller.app VisionCameraInstaller.zip
   xcrun notarytool submit VisionCameraInstaller.zip --keychain-profile <profile> --wait
   xcrun stapler staple native/macos/build/VisionCameraInstaller.app
   ```
   `notarytool` and `stapler` ship with the Command Line Tools.
6. **Install:** copy the app to `/Applications`, run `--install`, and approve it once in System
   Settings. SIP, AMFI and developer mode stay untouched.
7. **C# side:** nothing to change. At startup Vision opens the first installed camera of
   `KnownVirtualCameras.Preference` that exposes a sink stream: this extension (matched by the
   device UID from `contract.json`), then OBS. Restart Vision after activating the extension.

Later the extension could be embedded straight into the Vision `.app`, with the C# app calling
`OSSystemExtensionManager` itself. The separate installer exists only so this directory doesn't
depend on how the C# app bundle is produced.
