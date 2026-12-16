#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:?Usage: bash scripts/linux/build-appimage.sh <version>}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/artifacts"
WORK="$OUT/appimage"
APPDIR="$WORK/Vision.AppDir"
TOOL="$WORK/appimagetool-x86_64.AppImage"
TOOL_URL="https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage"

rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/lib/vision"

dotnet publish "$ROOT/src/Vision.Desktop.Avalonia" -c Release -r linux-x64 --self-contained true \
    -p:Version="$VERSION" -o "$APPDIR/usr/lib/vision"

cp -r "$ROOT/scripts/linux" "$APPDIR/usr/lib/vision/scripts"
rm -f "$APPDIR/usr/lib/vision/scripts/build-appimage.sh"
chmod +x "$APPDIR/usr/lib/vision/Vision" "$APPDIR/usr/lib/vision/scripts/"*.sh

install -Dm755 "$ROOT/packaging/linux/AppRun" "$APPDIR/AppRun"
install -Dm644 "$ROOT/packaging/linux/vision.desktop" "$APPDIR/vision.desktop"
install -Dm644 "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" "$APPDIR/vision.png"
install -Dm644 "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" "$APPDIR/usr/share/icons/hicolor/256x256/apps/vision.png"

if [[ ! -x "$TOOL" ]]; then
    curl -fL -o "$TOOL" "$TOOL_URL"
    chmod +x "$TOOL"
fi

ARCH=x86_64 "$TOOL" --appimage-extract-and-run "$APPDIR" "$OUT/Vision-$VERSION-x86_64.AppImage"
echo "Created $OUT/Vision-$VERSION-x86_64.AppImage"
