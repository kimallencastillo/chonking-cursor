#!/usr/bin/env bash
# Redraws the website's pictures (docs/pets, docs/img, docs/pets.js) from the app's code.
# Run from WSL after changing how a pet looks or adding one. Needs Python with Pillow.
set -euo pipefail
cd "$(dirname "$0")/.."

win_local=$(cd /mnt/c && cmd.exe /c 'echo %LOCALAPPDATA%' 2>/dev/null | tr -d '\r')
work="$(wslpath "$win_local")/ChonkingCursor/site-export"
rm -rf "$work"
mkdir -p "$work/out"

/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /optimize+ /main:ChonkingCursorApp.Export \
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:export-site.exe ChonkingCursor.cs 'tools\ExportSite.cs'
mv export-site.exe "$work/"
"$work/export-site.exe" "$(wslpath -w "$work/out")"

mkdir -p docs/img docs/sounds
rm -rf docs/pets
# Converting is far quicker from a copy on the Linux side.
local_copy=$(mktemp -d)
cp -r "$work/out/." "$local_copy/"
python3 -I tools/webp.py "$local_copy" docs
rm -rf "$local_copy"
cp "$work/out/pets.js" docs/
cp "$work/out/sounds/meow.wav" sounds/*.wav docs/sounds/
rm -rf "$work"
echo "Website pictures are up to date."
