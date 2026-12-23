#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"

case "${1:-$(uname -m)}" in
    arm64) rid=osx-arm64 ;;
    x86_64|x64) rid=osx-x64 ;;
    *) echo "Usage: $0 [arm64|x64]" >&2; exit 1 ;;
esac

mkdir -p dist
work=$(mktemp -d "$PWD/dist/.four.XXXXXX")
trap 'rm -rf "$work"' EXIT
app="$work/Four.app"
bin="$app/Contents/MacOS"
resources="$app/Contents/Resources"
mkdir -p "$bin/Server" "$resources"

flags=(-c Release -r "$rid" --self-contained true -p:PublishSingleFile=true
    -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None)
dotnet publish Client "${flags[@]}" -o "$work/client"
dotnet publish Server "${flags[@]}" -o "$work/server"
cp "$work/client/Four.Client" "$bin/"
cp "$work/server/Four.Server" "$bin/Server/"
cp Client/Fonts/OFL.txt "$resources/"

cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleExecutable</key><string>Four.Client</string>
  <key>CFBundleIdentifier</key><string>game.four.client</string>
  <key>CFBundleName</key><string>Четыре в ряд</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.0.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>CFBundleIconFile</key><string>Four.icns</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSLocalNetworkUsageDescription</key><string>Подключение к игровому серверу в локальной сети.</string>
</dict>
</plist>
PLIST

icons="$work/Four.iconset"
mkdir "$icons"
sips -s format png Client/Four.ico --out "$work/icon.png" >/dev/null
for size in 16 32 128 256; do
    sips -z "$size" "$size" "$work/icon.png" --out "$icons/icon_${size}x${size}.png" >/dev/null
    if (( size < 256 )); then
        sips -z "$((2*size))" "$((2*size))" "$work/icon.png" --out "$icons/icon_${size}x${size}@2x.png" >/dev/null
    fi
done
iconutil -c icns "$icons" -o "$resources/Four.icns"
codesign --force --sign - "$bin/Server/Four.Server"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
ditto -c -k --keepParent "$app" "dist/Four-$rid.zip"
mkdir -p dist/Four.app
rsync -a "$app/" dist/Four.app/
codesign --verify --deep --strict dist/Four.app
echo "dist/Four.app  dist/Four-$rid.zip"
