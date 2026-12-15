#!/usr/bin/env bash
# Publishes the macOS head self-contained for Apple silicon and wraps it into an ad-hoc signed Vision.app.
#
#   bash scripts/macos/build-app.sh [--dmg] [version]
#
# version defaults to <Version> from Directory.Build.props. Output: artifacts/macos/Vision.app
# (and artifacts/macos/Vision-<version>-arm64.dmg with --dmg). Needs only the .NET SDK and the
# Command Line Tools (sips, iconutil, plutil, codesign, hdiutil).
#
# The signature is ad-hoc ("-"): fine on the Mac that built it, but a copy downloaded elsewhere is
# quarantined and Gatekeeper refuses it. See README "macOS port" for the xattr workaround.
set -euo pipefail

MAKE_DMG=false
if [[ "${1:-}" == "--dmg" ]]; then
    MAKE_DMG=true
    shift
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
PROJECT="$ROOT/src/Vision.Desktop.MacOS/Vision.Desktop.MacOS.csproj"
PACKAGING="$ROOT/packaging/macos"
OUT="$ROOT/artifacts/macos"
WORK="$OUT/work"
APP="$OUT/Vision.app"
RID="osx-arm64"

VERSION="${1:-$(dotnet msbuild "$PROJECT" -getProperty:Version)}"
COPYRIGHT="$(dotnet msbuild "$PROJECT" -getProperty:Copyright)"
# Single source of truth for the bundle id: MacBundle.Identifier (also used by the LaunchAgent).
BUNDLE_ID="$(sed -n 's/.*const string Identifier = "\(.*\)";.*/\1/p' \
    "$ROOT/src/Vision.Desktop.MacOS.Platform/Services/MacBundle.cs")"
[[ -n "$BUNDLE_ID" ]] || { echo "error: MacBundle.Identifier not found" >&2; exit 1; }

rm -rf "$APP" "$WORK"
mkdir -p "$WORK" "$APP/Contents/MacOS" "$APP/Contents/Resources"

dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true \
    -p:Version="$VERSION" -o "$WORK/publish"

# .NET resolves Assets/ and the native libraries next to the executable (AppContext.BaseDirectory).
cp -R "$WORK/publish/." "$APP/Contents/MacOS/"

sed -e "s|@BUNDLE_ID@|$BUNDLE_ID|g" \
    -e "s|@VERSION@|$VERSION|g" \
    -e "s|@COPYRIGHT@|$COPYRIGHT|g" \
    "$PACKAGING/Info.plist.in" >"$APP/Contents/Info.plist"
plutil -lint -s "$APP/Contents/Info.plist"
printf 'APPL????' >"$APP/Contents/PkgInfo"

# The source icon is 256 px; the larger slots are upscaled so Finder and the Dock always find a size.
ICONSET="$WORK/Vision.iconset"
mkdir -p "$ICONSET"
for size in 16 32 128 256 512; do
    sips -z "$size" "$size" "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" \
        --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
    double=$((size * 2))
    sips -z "$double" "$double" "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" \
        --out "$ICONSET/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/Vision.icns"

# Hardened runtime + the entitlements .NET needs (JIT, W^X exceptions, unsigned-by-team dylibs) and camera access.
codesign --force --deep --options runtime --timestamp=none \
    --entitlements "$PACKAGING/Vision.entitlements" -s - "$APP"
codesign --verify --deep --strict "$APP"
echo "Created $APP"

if $MAKE_DMG; then
    DMG="$OUT/Vision-$VERSION-arm64.dmg"
    STAGE="$WORK/dmg"
    mkdir -p "$STAGE"
    cp -R "$APP" "$STAGE/"
    ln -s /Applications "$STAGE/Applications"
    rm -f "$DMG"
    hdiutil create -volname "Vision $VERSION" -srcfolder "$STAGE" -fs HFS+ -format UDZO -ov "$DMG" >/dev/null
    echo "Created $DMG"
fi
