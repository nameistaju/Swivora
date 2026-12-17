# SwivoraWin

Lightweight Windows 11 dual curved edge-notch productivity widget built in C# / WPF with zero external runtime dependencies.

## Features
- **Left Notch (Drop & Tools):** Drag-and-drop file parking shelf with live image thumbnails, `WM_CLIPBOARDUPDATE` clipboard history & pinned snippets, auto-saving scratchpad, RustyFiles folder bookmarks, workspace presets, quick math calculator, Keep Awake, Mic Mute, and Snipping Tool.
- **Right Notch (Overview & Customize):** Duolingo-style streak rings (with Study icon, Streak Freezes, and flame counters), Year/Month progress dots, Date/Pomodoro/Upcoming tasks & Mini Calendar, dynamic album-tinted Now Playing media card, Hitodama-style slanted Wallpaper Carousel, live CPU/RAM/Battery vitals, and a full Customize Studio (`✎`).
- **Right-Edge Smart Drop:** Drag files to the right edge for offline Windows OCR, `< 1 MB` JPEG compression, multi-size `.ICO` generation, and native `.ZIP` bundling.
- **Sticker Icon Assets:** Die-cut pastel sticker icons in `assets/icons/` and rendered natively in WPF.
- **Fullscreen Auto-Suppress & Global Hotkeys:** `Alt+Left`, `Alt+Right`, `Ctrl+Shift+V`, `Ctrl+Shift+M`, plus Start with Windows tray toggle.

## Build & Run
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
