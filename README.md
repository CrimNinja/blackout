# Blackout

**One shortcut to darken every screen except the one you're watching.**

![Before: all three screens lit. After Ctrl+Alt+B: only the TV is lit.](assets/demo.svg)

Bright side monitors are distracting during a movie or a game. Blackout makes them dark with a hotkey, and the same hotkey puts them back.

## Features

- **Properly dark.** Each side screen is covered in black, and its backlight is turned down too, because black on an LCD still glows.
- **Nothing moves.** The monitors stay on, so your windows stay where they are.
- **Stays out of the way.** It never takes focus from your game or video.
- **Puts things back.** Each monitor returns to its own original brightness, even if the app or PC crashed while dark.

## Install

You need Windows, [PowerShell 7](https://aka.ms/powershell) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/CrimNinja/blackout.git
cd blackout
pwsh -ExecutionPolicy Bypass -File .\install.ps1
```

This builds the app, adds a desktop shortcut and starts Blackout at sign-in. Run it again to update, or add `-Uninstall` to remove everything.

## Use

Any of these switches between dark and normal:

- Press **Ctrl+Alt+B**
- Open the desktop shortcut
- Left-click the tray icon

Double-clicking a dark screen also restores everything.

The screen that stays lit is the one set as your **main display** in Windows display settings.

## Settings

Right-click the tray icon and choose **Open settings file**. After a change, exit Blackout and start it again.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Hotkey` | `Ctrl+Alt+B` | `Ctrl`, `Alt`, `Shift` and `Win` plus a key, or a single key such as `Pause` |
| `DimBacklight` | `true` | Set to `false` to show black without changing monitor brightness |

## Command line

| Command | What it does |
| --- | --- |
| `Blackout.exe` | Switches between dark and normal, starting the app if needed |
| `Blackout.exe --tray` | Starts in the tray without darkening anything |
| `Blackout.exe --exit` | Restores the screens and closes the app |

## Troubleshooting

**A side screen still glows faintly.** Most LCD backlights don't go fully off at zero brightness. Only an OLED, or switching the monitor off, is perfectly black.

**The brightness doesn't change.** Check that DDC/CI is turned on in the monitor's own menu. The screen is still covered in black without it.

**The hotkey does nothing.** Another app may be using it. Blackout shows a warning at startup if so; choose a different `Hotkey` in the settings.

## How it works

| File | Role |
| --- | --- |
| `Program.cs` | Entry point; a second launch signals the running copy |
| `TrayApp.cs` | Tray icon, global hotkey and the dark/normal switch |
| `Overlay.cs` | The black, always-on-top window that never takes focus |
| `Backlight.cs` | Brightness control over DDC/CI, with crash recovery |
| `Settings.cs` | Settings file and hotkey parsing |

## License

[MIT](LICENSE)
