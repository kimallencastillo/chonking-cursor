# Chonking Cursor

A small free desktop cat for Windows. It walks to where you point, runs when you move the mouse fast,
smacks the pointer when you click, gets dizzy when you circle the mouse, and falls asleep when you stop.

![The cat's movements](demo.gif)

## Download

**[Download ChonkingCursor.exe](https://github.com/kimallencastillo/chonking-cursor/releases/latest/download/ChonkingCursor.exe)**

No installer: double-click the file and the cat appears.

The exe is not code-signed, so Windows may say "Windows protected your PC".
Choose **More info**, then **Run anyway**. If you would rather not, read the source and build it yourself.

Needs Windows with .NET Framework 4, which Windows 10 and 11 already include.

## Use

**Manager window:** double-click the tray icon (or run the program again) to pick a cat from pictures
and change every setting in one place.

Right-click the catnip icon in the system tray (it may be under the `^` arrow) to change the cat theme, size,
sounds (off by default), the catnip pointer, the white border, hide during full screen,
see-through while typing, meow, roll, pause, or quit.

**Cat themes:** Orange tabby, Orange & white, Calico, Black, White, Gray, Siamese, British Shorthair,
Persian, Scottish Fold, Bengal, Sphynx, Askal (puspin) and Pink.

- **Typing:** the cat turns see-through so you can read your text. Move the mouse and it turns solid again.
- **Full screen:** during a full-screen game, video or slideshow the cat hides and the normal pointer comes back.
  For a game in an ordinary window, use Pause.
- **Pointer:** the catnip (the leaf tip is the click point) replaces the normal arrow and link hand while the app runs.
  Quitting restores them. If the app was force-closed and the catnip stays, run `ChonkingCursor.exe --restore`
  or sign out and in.
- **Start with Windows:** press Win+R, type `shell:startup`, and put a shortcut to the exe there.

## Privacy

The app makes no network connections. To know when to turn see-through, it checks whether a typing key
is being pressed; it does not record or store what you type. Your menu choices are saved in
`%APPDATA%\ChonkingCursor\settings.txt`.

## Build

On Windows, run `build.bat`. From WSL, run `bash build.sh`, which also copies the exe to
`%LOCALAPPDATA%\ChonkingCursor`. Nothing to install: both use the C# compiler built into Windows.

## License

[MIT](LICENSE)
