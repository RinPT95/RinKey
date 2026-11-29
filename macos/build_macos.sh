#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
VERSION="${1:-2.2.0}"
BUILD_DIR="$SCRIPT_DIR/build"
APP_BUNDLE="$BUILD_DIR/RinKey.app"
DMG_OUT="$SCRIPT_DIR/dist/RinKey_macOS_Universal_${VERSION}.dmg"
ZIP_OUT="$SCRIPT_DIR/dist/RinKey_macOS_Universal_${VERSION}.zip"

echo "=================================================================="
echo "  RinKey v${VERSION} — Build Universal Binary cho macOS (10.15+)"
echo "  Ho tro tat ca doi MacBook: Intel (x86_64) & Apple Silicon (M1-M4)"
echo "=================================================================="

rm -rf "$BUILD_DIR" "$SCRIPT_DIR/dist"
mkdir -p "$BUILD_DIR/arm64" "$BUILD_DIR/x86_64" "$APP_BUNDLE/Contents/MacOS" "$APP_BUNDLE/Contents/Resources" "$SCRIPT_DIR/dist"

SWIFT_FILES=("$SCRIPT_DIR"/Sources/*.swift)
COMMON_FLAGS=(
    -swift-version 5
    -O
    -framework Cocoa
    -framework Carbon
    -framework ApplicationServices
)

echo "[1/5] Bien dich kien truc Apple Silicon (arm64-apple-macosx10.15)..."
swiftc -target arm64-apple-macosx11.0 "${COMMON_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_DIR/arm64/RinKey"

echo "[2/5] Bien dich kien truc Intel Mac (x86_64-apple-macosx10.15)..."
swiftc -target x86_64-apple-macosx10.15 "${COMMON_FLAGS[@]}" "${SWIFT_FILES[@]}" -o "$BUILD_DIR/x86_64/RinKey"

echo "[3/5] Gop thanh Universal Binary (lipo) & dong goi RinKey.app..."
lipo -create "$BUILD_DIR/arm64/RinKey" "$BUILD_DIR/x86_64/RinKey" -output "$APP_BUNDLE/Contents/MacOS/RinKey"
chmod +x "$APP_BUNDLE/Contents/MacOS/RinKey"
lipo -info "$APP_BUNDLE/Contents/MacOS/RinKey"

sed "s/<string>2.2.0<\/string>/<string>${VERSION}<\/string>/g" "$SCRIPT_DIR/Info.plist" > "$APP_BUNDLE/Contents/Info.plist"
cp "$SCRIPT_DIR/Resources/AppIcon.icns" "$APP_BUNDLE/Contents/Resources/AppIcon.icns"
cp "$SCRIPT_DIR/Resources/RinKey_Logo.png" "$APP_BUNDLE/Contents/Resources/RinKey_Logo.png"

# Ad-hoc sign so macOS Gatekeeper/Accessibility tracks identity cleanly
codesign --force --deep --sign - "$APP_BUNDLE"

echo "[4/5] Chay tu kiem thu tu dong 70+ ca test (--selftest)..."
"$APP_BUNDLE/Contents/MacOS/RinKey" --selftest

echo "[5/5] Dong goi bo cai dat .dmg (keo tha vao Applications) va .zip..."
DMG_STAGE="$BUILD_DIR/dmg_stage"
mkdir -p "$DMG_STAGE"
cp -R "$APP_BUNDLE" "$DMG_STAGE/RinKey.app"
ln -s /Applications "$DMG_STAGE/Applications"

hdiutil create \
    -volname "RinKey ${VERSION}" \
    -srcfolder "$DMG_STAGE" \
    -ov \
    -format UDZO \
    "$DMG_OUT"

(cd "$BUILD_DIR" && zip -r -y "$ZIP_OUT" "RinKey.app" >/dev/null)

echo ""
echo "[THANH CONG] Da xuat bo cai dat macOS Universal:"
echo "  - DMG: $DMG_OUT"
echo "  - ZIP: $ZIP_OUT"
