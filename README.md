# Chonking Cursor

A small free desktop cat (or dog) for Windows. It walks to where you point, runs when you move the mouse fast,
smacks the pointer when you click, rolls when you scroll, gets dizzy when you circle the mouse, and falls
asleep when you stop. Before it dozes off it may lick a paw, scratch, stretch and yawn, play with a ball, or knock
over a glass of water.

![What the pets do](demo.gif)

## Download

**[Download ChonkingCursorSetup.exe](https://github.com/kimallencastillo/chonking-cursor/releases/latest/download/ChonkingCursorSetup.exe)**

The setup installs for your user only (no administrator password), adds Chonking Cursor to the Start menu, and can
start it with Windows. Remove it from **Settings > Apps** like any other program.

Prefer not to install? [ChonkingCursor.exe](https://github.com/kimallencastillo/chonking-cursor/releases/latest/download/ChonkingCursor.exe) is the whole app: double-click it and the cat appears.

The files are not code-signed, so Windows may say "Windows protected your PC".
Choose **More info**, then **Run anyway**. If you would rather not, read the source and build it yourself.

Needs Windows with .NET Framework 4, which Windows 10 and 11 already include.

## Use

**Manager window:** double-click the tray icon (or run the program again) to pick a cat or dog from pictures
and change every setting in one place.

Right-click the catnip icon in the system tray (it may be under the `^` arrow) to change the cat or dog theme, size,
sounds (off by default), the pointer, the white border, hide during full screen,
see-through while typing, meow or bark, roll, pause, or quit.

**Cat themes:** Sadgorl (Putol), Nyetnyet (Liit), Orange tabby, Orange & white, Calico, Black, White, Gray, Siamese, British Shorthair,
Persian, Scottish Fold, Bengal, Sphynx, Askal (puspin) and Pink.

**Dog themes:** Askal (aspin), Shih Tzu (chocoliver, two-tone, gold, black), Pomeranian, Pug, Poodle, Chihuahua,
Husky, Shiba Inu, Golden Retriever, Beagle, Dalmatian and Black Lab.
A dog wags its tail, barks in its breed's own voice (the Husky howls), and gets a bone pointer (and tray icon) in place of the catnip.

- **Names:** press **Rename** (manager window or tray menu) to give a pet your own name. Each pet keeps its own;
  clear the box to get the original back.
- **Updates:** press **Check for updates** (manager window or tray menu). The app downloads the new version,
  replaces itself and restarts, so there is nothing to download again by hand.
- **Typing:** the cat turns see-through so you can read your text. Move the mouse and it turns solid again.
- **Full screen:** during a full-screen game, video or slideshow the cat hides and the normal pointer comes back.
  For a game in an ordinary window, use Pause.
- **Pointer:** the catnip (the leaf tip is the click point) replaces the normal arrow and link hand while the app runs.
  Quitting restores them. If the app was force-closed and the catnip stays, run `ChonkingCursor.exe --restore`
  or sign out and in.
- **Start with Windows:** tick it in the setup, or press Win+R, type `shell:startup`, and put a shortcut to the exe there.

## Privacy

The app goes online only when you press **Check for updates**: it asks GitHub for the newest release and, if
you agree, downloads it. To know when to turn see-through, it checks whether a typing key
is being pressed; it does not record or store what you type. To roll when you scroll, it watches for the
mouse wheel. Your menu choices are saved in `%APPDATA%\ChonkingCursor\settings.txt`, and the names you give your pets in `names.txt` beside it.

## Build

On Windows, run `build.bat`. From WSL, run `bash build.sh`, which also copies the exe to
`%LOCALAPPDATA%\ChonkingCursor`. Nothing to install: both use the C# compiler built into Windows.

The setup is made from `installer.iss` with [Inno Setup 6](https://jrsoftware.org/isinfo.php): after building the exe,
open that file in Inno Setup, or from WSL run `bash tools/build-installer.sh`.

To publish an update, raise `AssemblyVersion` in `ChonkingCursor.cs` and create a GitHub release tagged to match
(such as `v1.3.0`) with `ChonkingCursorSetup.exe` and `ChonkingCursor.exe` attached (**Check for updates**
downloads the second).

## License

[MIT](LICENSE)

The dog sounds are real recordings, trimmed and levelled, all released CC0 (free to reuse) by their authors:
Askal by [HaelDB](https://opengameart.org/content/dog-barking-mono); Shih Tzu by [Glitchedtones](https://freesound.org/s/372571/), Pomeranian by [yunjish](https://freesound.org/s/608732/),
Pug by [RICHERlandTV](https://freesound.org/s/273689/), Poodle by [fabiopx](https://freesound.org/s/170015/), Chihuahua by [TheKingOfGeeks360](https://freesound.org/s/842355/),
Husky by [simcotter](https://freesound.org/s/115357/), Shiba Inu by [NachtmahrTV](https://freesound.org/s/553189/), Golden Retriever by [RafaStone](https://freesound.org/s/264332/),
Beagle by [16G_Panska_Dolezal_Stepan](https://freesound.org/s/498700/), Black Lab by [iccleste](https://freesound.org/s/260773/). The Dalmatian borrows a large dog recorded by [craigsmith](https://freesound.org/s/479638/).
