#!/bin/bash
# Builds VisionCameraInstaller.app with the Vision camera extension embedded, using only the
# Command Line Tools (swiftc, codesign, plutil); no Xcode project.
#
#   bash native/macos/build.sh
#
# Signing defaults to ad-hoc (dev-only, see README.md). For a paid Apple Developer account:
#   SIGNING_IDENTITY="Developer ID Application: Name (TEAMID)" TEAM_ID=TEAMID \
#   HOST_PROFILE=path/to/installer.provisionprofile [EXTENSION_PROFILE=...] bash native/macos/build.sh
set -euo pipefail

BUNDLE_ID_PREFIX="io.github.th4uan.vision"
INSTALLER_ID="$BUNDLE_ID_PREFIX.installer"
# A system extension's bundle id must start with its containing app's bundle id.
EXTENSION_ID="$INSTALLER_ID.camera-extension"
VERSION="${VERSION:-1.0.0}"
BUILD_NUMBER="${BUILD_NUMBER:-1}"
TARGET="arm64-apple-macos13"

SIGNING_IDENTITY="${SIGNING_IDENTITY:--}"
TEAM_ID="${TEAM_ID:-}"
HOST_PROFILE="${HOST_PROFILE:-}"
EXTENSION_PROFILE="${EXTENSION_PROFILE:-}"

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD="$ROOT/build"
OBJ="$BUILD/obj"
APP="$BUILD/VisionCameraInstaller.app"
SYSEXT="$APP/Contents/Library/SystemExtensions/$EXTENSION_ID.systemextension"

if [[ "$SIGNING_IDENTITY" != "-" && -z "$TEAM_ID" ]]; then
    echo "error: TEAM_ID is required when SIGNING_IDENTITY is set" >&2
    exit 1
fi
if [[ "$SIGNING_IDENTITY" != "-" && -z "$HOST_PROFILE" ]]; then
    echo "warning: no HOST_PROFILE; macOS refuses the system-extension.install entitlement without one" >&2
fi

# The CMIO Mach service must live inside an app group the sandboxed extension belongs to.
# Apple's convention is "<TEAMID>.<bundle id>"; without a team (ad-hoc) the bare bundle id is used.
APP_GROUP="${TEAM_ID:+$TEAM_ID.}$EXTENSION_ID"
MACH_SERVICE_NAME="$APP_GROUP"

SWIFTC=(swiftc -target "$TARGET" -swift-version 5 -O -warnings-as-errors)

render() { # template output
    sed -e "s|@INSTALLER_ID@|$INSTALLER_ID|g" \
        -e "s|@EXTENSION_ID@|$EXTENSION_ID|g" \
        -e "s|@VERSION@|$VERSION|g" \
        -e "s|@BUILD_NUMBER@|$BUILD_NUMBER|g" \
        -e "s|@APP_GROUP@|$APP_GROUP|g" \
        -e "s|@MACH_SERVICE_NAME@|$MACH_SERVICE_NAME|g" \
        "$1" >"$2"
    plutil -lint -s "$2"
}

# Profile-backed signing needs the identifiers the profile grants in the entitlements too.
add_profile() { # bundle_contents profile entitlements bundle_id
    [[ -n "$2" ]] || return 0
    cp "$2" "$1/embedded.provisionprofile"
    /usr/libexec/PlistBuddy \
        -c "Add :com.apple.application-identifier string $TEAM_ID.$4" \
        -c "Add :com.apple.developer.team-identifier string $TEAM_ID" "$3"
}

sign() { # entitlements bundle
    local flags=(--force --options runtime --sign "$SIGNING_IDENTITY" --entitlements "$1")
    [[ "$SIGNING_IDENTITY" == "-" ]] || flags+=(--timestamp)
    codesign "${flags[@]}" "$2"
}

rm -rf "$BUILD"
mkdir -p "$OBJ" "$SYSEXT/Contents/MacOS" "$APP/Contents/MacOS"

echo "==> Checking frame routing and contract.json"
"${SWIFTC[@]}" -parse-as-library -o "$OBJ/ExtensionChecks" \
    "$ROOT/Tests/ExtensionChecks.swift" \
    "$ROOT/VisionCameraExtension/Sources/FrameRouter.swift" \
    "$ROOT/VisionCameraExtension/Sources/VisionCameraContract.swift"
"$OBJ/ExtensionChecks" "$ROOT/VisionCameraExtension/contract.json"

echo "==> Compiling camera extension"
"${SWIFTC[@]}" -module-name VisionCameraExtension -o "$SYSEXT/Contents/MacOS/$EXTENSION_ID" \
    "$ROOT"/VisionCameraExtension/Sources/*.swift

echo "==> Compiling installer"
"${SWIFTC[@]}" -module-name VisionCameraInstaller -o "$APP/Contents/MacOS/VisionCameraInstaller" \
    "$ROOT"/VisionCameraInstaller/Sources/*.swift

echo "==> Assembling bundles"
render "$ROOT/VisionCameraExtension/Info.plist.in" "$SYSEXT/Contents/Info.plist"
render "$ROOT/VisionCameraExtension/Entitlements.plist.in" "$OBJ/extension.entitlements"
render "$ROOT/VisionCameraInstaller/Info.plist.in" "$APP/Contents/Info.plist"
render "$ROOT/VisionCameraInstaller/Entitlements.plist.in" "$OBJ/installer.entitlements"
add_profile "$SYSEXT/Contents" "$EXTENSION_PROFILE" "$OBJ/extension.entitlements" "$EXTENSION_ID"
add_profile "$APP/Contents" "$HOST_PROFILE" "$OBJ/installer.entitlements" "$INSTALLER_ID"

echo "==> Signing with identity '$SIGNING_IDENTITY'"
sign "$OBJ/extension.entitlements" "$SYSEXT"
sign "$OBJ/installer.entitlements" "$APP"
codesign --verify --deep --strict "$APP"

echo "==> Built $APP"
