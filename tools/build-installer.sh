#!/usr/bin/env bash
# Builds ChonkingCursor.exe and then ChonkingCursorSetup.exe from WSL.
# Needs Inno Setup 6 on Windows: winget install JRSoftware.InnoSetup
set -euo pipefail
cd "$(dirname "$0")/.."
bash build.sh

win_local=$(cd /mnt/c && cmd.exe /c 'echo %LOCALAPPDATA%' 2>/dev/null | tr -d '\r')
iscc="$(wslpath "$win_local")/Programs/Inno Setup 6/ISCC.exe"
[ -x "$iscc" ] || iscc="/mnt/c/Program Files (x86)/Inno Setup 6/ISCC.exe"

# Inno Setup is happier with its files on the Windows side.
work="$(wslpath "$win_local")/ChonkingCursor/installer"
rm -rf "$work"
mkdir -p "$work"
cp ChonkingCursor.exe icon.ico installer.iss "$work/"
"$iscc" /Qp "$(wslpath -w "$work/installer.iss")"
cp "$work/ChonkingCursorSetup.exe" .
rm -rf "$work"
echo "Built ChonkingCursorSetup.exe"
