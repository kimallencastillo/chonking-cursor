#!/usr/bin/env bash
# Builds ChonkingCursor.exe from WSL with the C# compiler that ships with Windows,
# and copies it to %LOCALAPPDATA%\ChonkingCursor so it runs from a normal Windows folder.
set -euo pipefail
cd "$(dirname "$0")"
sounds=()
for f in sounds/*.wav; do sounds+=("/resource:$f,$(basename "$f")"); done
/mnt/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:winexe /optimize+ /win32icon:icon.ico \
  /r:System.Windows.Forms.dll /r:System.Drawing.dll "${sounds[@]}" /out:ChonkingCursor.exe ChonkingCursor.cs
win_local=$(cd /mnt/c && cmd.exe /c 'echo %LOCALAPPDATA%' 2>/dev/null | tr -d '\r')
dest="$(wslpath "$win_local")/ChonkingCursor"
mkdir -p "$dest"
cp ChonkingCursor.exe "$dest/"
echo "Built. Installed copy: $win_local\\ChonkingCursor\\ChonkingCursor.exe"
