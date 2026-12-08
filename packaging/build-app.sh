#!/bin/zsh
# Builds dist/Enklare Backup.app (Apple Silicon) including the Dock icon.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dist="$root/dist"
app="$dist/Enklare Backup.app"
work="$dist/work"

rm -rf "$app" "$work"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$work/icon.iconset"

echo "Publishing..."
dotnet publish "$root/EnklareBackup.App" -c Release -r osx-arm64 --self-contained true -o "$work/publish" -v quiet
cp -R "$work/publish/." "$app/Contents/MacOS/"

echo "Creating icon..."
swift "$root/packaging/make-icon.swift" "$work/icon_1024.png"
for s in 16 32 128 256 512; do
  sips -z $s $s "$work/icon_1024.png" --out "$work/icon.iconset/icon_${s}x${s}.png" > /dev/null
  sips -z $((s * 2)) $((s * 2)) "$work/icon_1024.png" --out "$work/icon.iconset/icon_${s}x${s}@2x.png" > /dev/null
done
iconutil -c icns "$work/icon.iconset" -o "$app/Contents/Resources/AppIcon.icns"

cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Enklare Backup</string>
  <key>CFBundleDisplayName</key><string>Enklare Backup</string>
  <key>CFBundleIdentifier</key><string>se.devtrafik.enklarebackup</string>
  <key>CFBundleExecutable</key><string>EnklareBackup.App</string>
  <key>CFBundleIconFile</key><string>AppIcon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSRemovableVolumesUsageDescription</key><string>EnklareBackup writes the backup to your external disk.</string>
  <key>NSDocumentsFolderUsageDescription</key><string>EnklareBackup reads the folders you choose to back up.</string>
</dict>
</plist>
PLIST

codesign --force --deep --sign - "$app" > /dev/null
rm -rf "$work"
echo "Done: $app"
