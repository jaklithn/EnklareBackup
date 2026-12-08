#!/bin/zsh
# Builds dist/Enklare Backup.app (Apple Silicon). Pass --open to start the app afterwards.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
app="$root/dist/Enklare Backup.app"

rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"

echo "Publishing..."
dotnet publish "$root/EnklareBackup.App" -c Release -r osx-arm64 --self-contained true -o "$app/Contents/MacOS" -v quiet
cp "$root/EnklareBackup.App/Assets/AppIcon.icns" "$app/Contents/Resources/AppIcon.icns"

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
echo "Done: $app"

if [[ "${1:-}" == "--open" ]]; then
  open "$app"
fi
