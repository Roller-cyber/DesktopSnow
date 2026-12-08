#!/bin/bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
SRC_DIR="$SCRIPT_DIR/Sources"
DIST_DIR="$SCRIPT_DIR/dist"
APP_DIR="$DIST_DIR/DesktopSnow.app"
CONTENTS_DIR="$APP_DIR/Contents"
MACOS_DIR="$CONTENTS_DIR/MacOS"
RES_DIR="$CONTENTS_DIR/Resources"
FW_DIR="$CONTENTS_DIR/Frameworks"
BUILD_TMP="$SCRIPT_DIR/.build_tmp"

if ! command -v swiftc >/dev/null 2>&1; then
    echo "Не найден компилятор Swift (swiftc)."
    echo "Установите Xcode Command Line Tools командой: xcode-select --install"
    xcode-select --install >/dev/null 2>&1 || true
    exit 1
fi

rm -rf "$BUILD_TMP" "$APP_DIR"
mkdir -p "$BUILD_TMP" "$MACOS_DIR" "$RES_DIR" "$FW_DIR" "$DIST_DIR"

SWIFT_FILES=(
    "$SRC_DIR/ColorCompat.swift"
    "$SRC_DIR/Settings.swift"
    "$SRC_DIR/Updater.swift"
    "$SRC_DIR/SpriteCache.swift"
    "$SRC_DIR/WindowTracker.swift"
    "$SRC_DIR/SnowSimulation.swift"
    "$SRC_DIR/OverlayWindow.swift"
    "$SRC_DIR/SnowmanPainter.swift"
    "$SRC_DIR/SnowmanWindow.swift"
    "$SRC_DIR/SnowmanController.swift"
    "$SRC_DIR/SettingsWindowController.swift"
    "$SRC_DIR/AppDelegate.swift"
    "$SRC_DIR/main.swift"
)

FRAMEWORKS=(-framework AppKit -framework CoreGraphics -framework QuartzCore)
RPATH_FLAGS=(-Xlinker -rpath -Xlinker @executable_path/../Frameworks -Xlinker -rpath -Xlinker /usr/lib/swift)

echo "Компиляция DesktopSnow (macOS 10.13+ Intel + Apple Silicon)..."
BUILT_ARCHS=()

if swiftc -O -swift-version 5 -target arm64-apple-macosx11.0 "${FRAMEWORKS[@]}" "${RPATH_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_TMP/DesktopSnow_arm64"; then
    BUILT_ARCHS+=("$BUILD_TMP/DesktopSnow_arm64")
fi

# Try macOS 10.13 target for x86_64 (MacBook Air 2010 High Sierra), fallback to 10.14/10.15 if SDK mandates
if swiftc -O -swift-version 5 -target x86_64-apple-macosx10.13 "${FRAMEWORKS[@]}" "${RPATH_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_TMP/DesktopSnow_x86_64"; then
    BUILT_ARCHS+=("$BUILD_TMP/DesktopSnow_x86_64")
elif swiftc -O -swift-version 5 -target x86_64-apple-macosx10.14 "${FRAMEWORKS[@]}" "${RPATH_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_TMP/DesktopSnow_x86_64"; then
    BUILT_ARCHS+=("$BUILD_TMP/DesktopSnow_x86_64")
elif swiftc -O -swift-version 5 -target x86_64-apple-macosx10.15 "${FRAMEWORKS[@]}" "${RPATH_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_TMP/DesktopSnow_x86_64"; then
    BUILT_ARCHS+=("$BUILD_TMP/DesktopSnow_x86_64")
fi

if [ "${#BUILT_ARCHS[@]}" -eq 2 ]; then
    echo "Сборка Universal Binary (Apple Silicon + Intel 10.13+)..."
    lipo -create "${BUILT_ARCHS[@]}" -output "$MACOS_DIR/DesktopSnow"
elif [ "${#BUILT_ARCHS[@]}" -eq 1 ]; then
    cp "${BUILT_ARCHS[0]}" "$MACOS_DIR/DesktopSnow"
else
    # Fallback for older Swift 4.2 on macOS 10.13 Command Line Tools
    swiftc -O "${FRAMEWORKS[@]}" "${RPATH_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$MACOS_DIR/DesktopSnow"
fi

chmod +x "$MACOS_DIR/DesktopSnow"
cp "$SCRIPT_DIR/Info.plist" "$CONTENTS_DIR/Info.plist"

# Bundle Swift 5 back-deployment stdlib dylibs inside Contents/Frameworks/ so macOS 10.13 High Sierra runs out of the box!
if xcrun --find swift-stdlib-tool >/dev/null 2>&1; then
    echo "Упаковка библиотек Swift Runtime для macOS 10.13..."
    xcrun swift-stdlib-tool --copy --verbose --platform macosx --scan-executable "$MACOS_DIR/DesktopSnow" --destination "$FW_DIR" >/dev/null 2>&1 || true
fi

echo "Генерация иконки приложения..."
ICONSET_DIR="$BUILD_TMP/AppIcon.iconset"
swift "$SCRIPT_DIR/make_icon.swift" "$ICONSET_DIR"
iconutil -c icns "$ICONSET_DIR" -o "$RES_DIR/AppIcon.icns"

# Ad-hoc codesign Frameworks + App bundle
codesign --force --deep --sign - "$APP_DIR" >/dev/null 2>&1 || true

ZIP_PATH="$DIST_DIR/DesktopSnow-macOS.zip"
rm -f "$ZIP_PATH"
ditto -c -k --sequesterRsrc --keepParent "$APP_DIR" "$ZIP_PATH"

rm -rf "$BUILD_TMP"
echo "Готово!"
echo "Приложение: $APP_DIR"
echo "Архив для отправки: $ZIP_PATH"
