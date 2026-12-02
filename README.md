# ScreenInk

Draw on top of anything on your Windows screen: slides, videos, code, a browser. A free alternative to Epic Pen.

## Features

- **Accurate ink.** Uses the native Windows Ink stack (WPF `InkCanvas`), so you get full pen pressure, every stylus packet (not just mouse moves), Bézier smoothing and real-time rendering on a separate thread.
- **Pixel-exact on every monitor.** Per-monitor-V2 DPI awareness, with one overlay per screen positioned in physical pixels. Ink lands right under the pen tip, even with mixed scaling such as a 4K laptop at 200% next to a 1080p monitor at 100%.
- **Pen-friendly.** Press-and-hold, flicks and tap feedback are turned off, so there is no lag and no stray right-clicks. The eraser end of the pen always erases.
- **Tools:** pen, highlighter, eraser (partial or whole-stroke), line, arrow, rectangle and ellipse. Hold **Shift** to snap to 45°, or to get a square or circle.
- **Mouse mode.** The overlay becomes fully click-through and your ink stays on screen, so you can keep using your apps.
- **Never steals focus.** Clicking the overlay or the toolbar won't take the keyboard away from PowerPoint, a game or your editor.
- **Whiteboard and blackboard** backgrounds.
- **Unlimited undo and redo** across all monitors. One erase gesture counts as one undo step.
- **Screenshots** of all screens with your ink, saved to `Pictures\ScreenInk` and copied to the clipboard.
- **Tray icon**, collapsible toolbar that you can drag between monitors, and settings that are remembered between sessions.

## Screenshots

<p align="center">
  <img src="docs/screenshots/toolbar.png" alt="ScreenInk drawing toolbar" height="560">
  <img src="docs/screenshots/settings.png" alt="ScreenInk settings, shortcuts, and developer links" height="560">
</p>

## A free Epic Pen alternative

ScreenInk is free to use and provides screen annotation tools including pen pressure, highlighter, eraser, shapes, screenshots, and whiteboard or blackboard backgrounds. It is an alternative to [Epic Pen](https://epicpen.com/), which also offers a free Basic edition. Compare their current features and terms on the [Epic Pen website](https://epicpen.com/).

## Shortcuts

| Always | |
|---|---|
| `Ctrl+Shift+D` | Switch between drawing and mouse |
| `Ctrl+Shift+H` | Hide or show everything |

**While drawing.** These shortcuts only work in draw mode, so they never steal keys from your other apps.

| Key | Action |
|---|---|
| `Esc` | Back to mouse mode |
| `P` `H` `E` | Pen, highlighter, eraser |
| `L` `A` `R` `O` | Line, arrow, rectangle, ellipse |
| `1`–`8` | Colours |
| `+` `-` / mouse wheel | Size |
| `Ctrl+Z`, `Ctrl+Y` | Undo, redo |
| `Delete` | Clear all |
| `W`, `B` | Whiteboard, blackboard |
| `S` | Screenshot |

## Build

**Option A: on Windows**
1. Install the .NET 8 SDK: `winget install Microsoft.DotNet.SDK.8`
2. Double-click `build.bat`. The output is `dist\ScreenInk.exe`, a single self-contained file of about 70 MB. Your target PC does not need .NET installed.

**Option B: GitHub Actions**
Push this folder to a GitHub repo. The workflow builds the `.exe` on `windows-latest`. For a versioned release, push a matching tag such as `v1.0.1`; the workflow publishes the portable `.exe` and a Windows installer to GitHub Releases.

The installer is unsigned. Windows may show a SmartScreen warning until the publisher establishes reputation or provides a trusted code-signing certificate.

**Develop:** `dotnet run --project src` or open `src/ScreenInk.csproj` in Visual Studio or Rider.

## Developer

**Shahin ABDI** — Python Developer, Data Engineer and Cloud Enthusiast  
GitHub: [@shahinabdi](https://github.com/shahinabdi) · [Website](https://www.shahinabdi.com) · [LinkedIn](https://www.linkedin.com/in/shahinabdi)

## Contributing

Contributions are welcome. To contribute:

1. Fork the repository and create a branch for your change.
2. Build and test ScreenInk locally.
3. Open a pull request with a clear description of the problem and your solution.
4. Include screenshots or steps to reproduce for visual or behaviour changes.

Please keep changes focused and preserve the existing Windows and WPF conventions.

## Notes

- Settings are stored in `%AppData%\ScreenInk\settings.json`. Errors, if any, are logged to `error.log` in the same folder.
- An overlay can't draw over windows that run as Administrator (for example Task Manager) unless ScreenInk also runs as Administrator. This is a Windows security rule (UIPI).
- Optional, for newer pens: WPF can use the modern WM_POINTER input stack. Add this to the `.csproj` and test whether your pen behaves better with it:
  ```xml
  <ItemGroup>
    <RuntimeHostConfigurationOption Include="Switch.System.Windows.Input.Stylus.EnablePointerSupport" Value="true" />
  </ItemGroup>
  ```

## Project layout

```
src/
  App.xaml(.cs)          startup, overlays per monitor, hotkeys, screenshot, tray
  OverlayWindow.*        transparent click-through InkCanvas for one monitor
  ToolbarWindow.*        the floating toolbar
  InkState.cs            current tool / colour / sizes / options
  UndoManager.cs         global grouped undo/redo
  ShapeBuilder.cs        line / arrow / rectangle / ellipse as ink strokes
  HotkeyManager.cs       RegisterHotKey wrapper (global + draw-mode-only keys)
  TrayIcon.cs, Settings.cs, NativeMethods.cs, app.manifest, icon.ico
```
