#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:?Usage: bash scripts/linux/build-appimage.sh <version>}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/artifacts"
WORK="$OUT/appimage"
APPDIR="$WORK/Vision.AppDir"
TOOL="$WORK/appimagetool-x86_64.AppImage"
TOOL_URL="https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage"
UPDATE_INFO="gh-releases-zsync|adamosmanski|Vision|latest|Vision-*x86_64.AppImage.zsync"
APP_ID="io.github.adamosmanski.Vision"

rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/lib/vision"

dotnet publish "$ROOT/src/Vision.Desktop.Avalonia" -c Release -r linux-x64 --self-contained true \
    -p:Version="$VERSION" -o "$APPDIR/usr/lib/vision"

cp -r "$ROOT/scripts/linux" "$APPDIR/usr/lib/vision/scripts"
rm -f "$APPDIR/usr/lib/vision/scripts/build-appimage.sh"
chmod +x "$APPDIR/usr/lib/vision/Vision" "$APPDIR/usr/lib/vision/scripts/"*.sh

LIBATOMIC="$(ldconfig -p | awk '/libatomic\.so\.1 .*x86-64/ { print $NF; exit }')"
if [[ -z "$LIBATOMIC" ]]; then
    echo "libatomic.so.1 not found - install it first (Debian/Ubuntu: sudo apt install libatomic1)" >&2
    exit 1
fi
cp -L "$LIBATOMIC" "$APPDIR/usr/lib/vision/libatomic.so.1"

ADB_ZIP="$WORK/platform-tools-linux.zip"
if [[ ! -f "$ADB_ZIP" ]]; then
    curl -fL -o "$ADB_ZIP" "https://dl.google.com/android/repository/platform-tools-latest-linux.zip"
fi
mkdir -p "$APPDIR/usr/lib/vision/adb"
python3 - "$ADB_ZIP" "$APPDIR/usr/lib/vision/adb" <<'PY'
import sys
import zipfile

with zipfile.ZipFile(sys.argv[1]) as archive:
    for name in ("adb", "NOTICE.txt"):
        with archive.open(f"platform-tools/{name}") as source, open(f"{sys.argv[2]}/{name}", "wb") as target:
            target.write(source.read())
PY
chmod +x "$APPDIR/usr/lib/vision/adb/adb"

install -Dm755 "$ROOT/packaging/linux/AppRun" "$APPDIR/AppRun"
install -Dm644 "$ROOT/packaging/linux/vision.desktop" "$APPDIR/$APP_ID.desktop"
install -Dm644 "$ROOT/packaging/linux/vision.desktop" "$APPDIR/usr/share/applications/$APP_ID.desktop"
install -Dm644 "$ROOT/packaging/linux/vision.appdata.xml" "$APPDIR/usr/share/metainfo/$APP_ID.appdata.xml"
install -Dm644 "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" "$APPDIR/vision.png"
install -Dm644 "$ROOT/src/Vision.Desktop.Avalonia/Assets/appicon.png" "$APPDIR/usr/share/icons/hicolor/256x256/apps/vision.png"

if [[ ! -x "$TOOL" ]]; then
    curl -fL -o "$TOOL" "$TOOL_URL"
    chmod +x "$TOOL"
fi

chmod -R a+rX "$APPDIR"

sed -i "s|@VERSION@|$VERSION|; s|@DATE@|$(date -u +%Y-%m-%d)|" "$APPDIR/usr/share/metainfo/$APP_ID.appdata.xml"

(cd "$OUT" && ARCH=x86_64 "$TOOL" --appimage-extract-and-run -u "$UPDATE_INFO" "$APPDIR" "Vision-$VERSION-x86_64.AppImage")
echo "Created $OUT/Vision-$VERSION-x86_64.AppImage"
echo "Created $OUT/Vision-$VERSION-x86_64.AppImage.zsync"
