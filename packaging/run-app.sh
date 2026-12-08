#!/bin/zsh
# Builds the .app bundle and opens it (shows the real Dock icon and app name).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
"$root/packaging/build-app.sh"
open "$root/dist/Enklare Backup.app"
