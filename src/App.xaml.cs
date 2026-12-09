using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace ScreenInk
{
    public partial class App : Application
    {
        public static InkState State { get; } = new InkState();
        public static UndoManager Undo { get; } = new UndoManager();
        public static new App Current => (App)Application.Current;

        private readonly List<OverlayWindow> _overlays = new List<OverlayWindow>();
        private ToolbarWindow? _toolbar;
        private TrayIcon? _tray;
        private HotkeyManager? _hotkeys;
        private DispatcherTimer? _topmostTimer;
        private Mutex? _mutex;
        private Settings _settings = new Settings();
        private bool _exiting;

        public static string ScreenshotFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ScreenInk");

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, "ScreenInk.SingleInstance.{6B1E0C8B-2F43-4C55-9C0E-91A5D7B1F7A2}", out bool isFirst);
            if (!isFirst)
            {
                MessageBox.Show("ScreenInk is already running — look for its icon in the system tray.",
                    "ScreenInk", MessageBoxButton.OK, MessageBoxImage.Information);
                _mutex = null;
                Shutdown();
                return;
            }

            base.OnStartup(e);

            DispatcherUnhandledException += (s, args) =>
            {
                LogError(args.Exception);
                args.Handled = true;
            };

            _settings = Settings.Load();
            _settings.ApplyTo(State);

            BuildOverlays();

            _toolbar = new ToolbarWindow(State, Undo);
            _toolbar.Left = -10000; // shown off-screen first, then placed once its size is known
            _toolbar.Show();
            _toolbar.SetCollapsed(_settings.ToolbarCollapsed);
            _toolbar.Center();

            _tray = new TrayIcon(this);
            RegisterHotkeys();

            State.Changed += OnStateChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SessionEnding += (s, args) => SaveSettings();

            // Other "always on top" windows (taskbar, popups) can climb above us; politely re-assert.
            _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _topmostTimer.Tick += (s, args) =>
            {
                if (State.IsDrawing) RaiseAll(); else RaiseToolbar();
            };
            _topmostTimer.Start();

            OnStateChanged();
        }

        // ---------- overlays ----------

        private void BuildOverlays()
        {
            foreach (var o in _overlays) o.Close();
            _overlays.Clear();
            Undo.Clear();

            foreach (var screen in WF.Screen.AllScreens)
            {
                var overlay = new OverlayWindow(State, Undo, screen.Bounds);
                Undo.Attach(overlay.Ink);
                _overlays.Add(overlay);
                if (State.InkVisible) overlay.Show();
            }
        }

        private void OnDisplaySettingsChanged(object? sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_exiting) return;
                var bounds = WF.Screen.AllScreens.Select(s => s.Bounds).ToArray();
                if (bounds.Length == _overlays.Count)
                {
                    for (int i = 0; i < bounds.Length; i++)
                    {
                        _overlays[i].ScreenBounds = bounds[i];
                        _overlays[i].EnsureBounds();
                    }
                }
                else
                {
                    // Monitor added/removed: start fresh surfaces.
                    BuildOverlays();
                }
                RaiseAll();
            }));
        }

        public void RaiseToolbar()
        {
            if (_toolbar != null && _toolbar.IsVisible) NativeMethods.BringToTopmost(_toolbar.Handle);
        }

        private void RaiseAll()
        {
            foreach (var o in _overlays)
                if (o.IsVisible) NativeMethods.BringToTopmost(o.Handle);
            RaiseToolbar();
        }

        private void OnStateChanged()
        {
            _hotkeys?.SetModalEnabled(State.IsDrawing && State.InkVisible);
            if (State.IsDrawing) RaiseAll();
        }

        // ---------- hotkeys ----------

        private void RegisterHotkeys()
        {
            if (_toolbar == null) return;
            _hotkeys = new HotkeyManager(_toolbar);

            var failed = new List<string>();
            if (!_hotkeys.AddGlobal(ModifierKeys.Control | ModifierKeys.Shift, Key.D, () => State.ToggleDraw()))
                failed.Add("Ctrl+Shift+D");
            if (!_hotkeys.AddGlobal(ModifierKeys.Control | ModifierKeys.Shift, Key.H, ToggleEverything))
                failed.Add("Ctrl+Shift+H");
            if (failed.Count > 0)
                _tray?.Notify("ScreenInk", $"{string.Join(", ", failed)} is used by another app. Use the toolbar or tray icon instead.");

            // Only active while drawing:
            _hotkeys.AddModal(ModifierKeys.None, Key.Escape, () => State.Tool = Tool.Cursor);
            _hotkeys.AddModal(ModifierKeys.None, Key.P, () => State.Tool = Tool.Pen);
            _hotkeys.AddModal(ModifierKeys.None, Key.H, () => State.Tool = Tool.Highlighter);
            _hotkeys.AddModal(ModifierKeys.None, Key.E, () => State.Tool = Tool.Eraser);
            _hotkeys.AddModal(ModifierKeys.None, Key.L, () => State.Tool = Tool.Line);
            _hotkeys.AddModal(ModifierKeys.None, Key.A, () => State.Tool = Tool.Arrow);
            _hotkeys.AddModal(ModifierKeys.None, Key.R, () => State.Tool = Tool.Rectangle);
            _hotkeys.AddModal(ModifierKeys.None, Key.O, () => State.Tool = Tool.Ellipse);

            Key[] digits = { Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.D6, Key.D7, Key.D8 };
            Key[] numpad = { Key.NumPad1, Key.NumPad2, Key.NumPad3, Key.NumPad4, Key.NumPad5, Key.NumPad6, Key.NumPad7, Key.NumPad8 };
            for (int i = 0; i < InkState.Palette.Length && i < digits.Length; i++)
            {
                var color = InkState.Palette[i];
                _hotkeys.AddModal(ModifierKeys.None, digits[i], () => State.PickColor(color));
                _hotkeys.AddModal(ModifierKeys.None, numpad[i], () => State.PickColor(color));
            }

            _hotkeys.AddModal(ModifierKeys.Control, Key.Z, () => Undo.Undo(), repeat: true);
            _hotkeys.AddModal(ModifierKeys.Control, Key.Y, () => Undo.Redo(), repeat: true);
            _hotkeys.AddModal(ModifierKeys.Control | ModifierKeys.Shift, Key.Z, () => Undo.Redo(), repeat: true);
            _hotkeys.AddModal(ModifierKeys.None, Key.Delete, ClearAll);
            _hotkeys.AddModal(ModifierKeys.None, Key.W, () => State.ToggleBoard(Board.White));
            _hotkeys.AddModal(ModifierKeys.None, Key.B, () => State.ToggleBoard(Board.Black));
            _hotkeys.AddModal(ModifierKeys.None, Key.S, TakeScreenshot);

            _hotkeys.AddModal(ModifierKeys.None, Key.Add, () => State.StepSize(+1), repeat: true);
            _hotkeys.AddModal(ModifierKeys.None, Key.Subtract, () => State.StepSize(-1), repeat: true);
            _hotkeys.AddModal(ModifierKeys.None, Key.OemPlus, () => State.StepSize(+1), repeat: true);
            _hotkeys.AddModal(ModifierKeys.None, Key.OemMinus, () => State.StepSize(-1), repeat: true);
        }

        // ---------- commands ----------

        public void ClearAll()
        {
            Undo.BeginGroup();
            foreach (var o in _overlays)
            {
                if (o.Ink.Strokes.Count > 0)
                    o.Ink.Strokes.Remove(new System.Windows.Ink.StrokeCollection(o.Ink.Strokes));
            }
            Undo.EndGroup();
        }

        public void ToggleToolbar()
        {
            if (_toolbar == null) return;
            if (_toolbar.IsVisible) _toolbar.Hide();
            else { _toolbar.Show(); RaiseToolbar(); }
        }

        public void CenterToolbar()
        {
            if (_toolbar == null) return;
            if (!_toolbar.IsVisible) _toolbar.Show();
            _toolbar.Center();
            RaiseToolbar();
        }

        public void ToggleEverything()
        {
            if (_toolbar == null) return;
            bool anythingVisible = _toolbar.IsVisible || State.InkVisible;
            if (anythingVisible)
            {
                State.InkVisible = false; // also switches to mouse mode
                _toolbar.Hide();
            }
            else
            {
                State.InkVisible = true;
                _toolbar.Show();
                RaiseAll();
            }
        }

        public async void TakeScreenshot()
        {
            if (_toolbar == null) return;
            double oldOpacity = _toolbar.Opacity;
            _toolbar.Opacity = 0; // keep the toolbar out of the picture
            try
            {
                await Task.Delay(150);

                SD.Rectangle vs = WF.SystemInformation.VirtualScreen; // physical pixels (per-monitor DPI aware)
                using var bmp = new SD.Bitmap(vs.Width, vs.Height, SD.Imaging.PixelFormat.Format32bppArgb);
                using (var g = SD.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(vs.Left, vs.Top, 0, 0, vs.Size,
                        SD.CopyPixelOperation.SourceCopy | SD.CopyPixelOperation.CaptureBlt);
                }

                Directory.CreateDirectory(ScreenshotFolder);
                string file = Path.Combine(ScreenshotFolder, $"ScreenInk_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png");
                bmp.Save(file, SD.Imaging.ImageFormat.Png);

                try { WF.Clipboard.SetImage(bmp); } catch { /* clipboard busy */ }

                _tray?.Notify("Screenshot saved", $"{Path.GetFileName(file)}\nAlso copied to the clipboard.");
            }
            catch (Exception ex)
            {
                LogError(ex);
                _tray?.Notify("Screenshot failed", ex.Message, error: true);
            }
            finally
            {
                _toolbar.Opacity = oldOpacity;
            }
        }

        public void OpenScreenshotFolder()
        {
            try
            {
                Directory.CreateDirectory(ScreenshotFolder);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ScreenshotFolder}\"") { UseShellExecute = true });
            }
            catch (Exception ex) { LogError(ex); }
        }

        // ---------- shutdown ----------

        private void SaveSettings()
        {
            _settings.CaptureFrom(State);
            if (_toolbar != null)
            {
                _settings.ToolbarCollapsed = _toolbar.Collapsed;
            }
            _settings.Save();
        }

        public void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;

            SaveSettings();
            _topmostTimer?.Stop();
            _hotkeys?.Dispose();
            _hotkeys = null;
            _tray?.Dispose();
            _tray = null;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

            foreach (var o in _overlays.ToArray()) o.Close();
            _overlays.Clear();
            _toolbar?.Close();

            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _tray?.Dispose();
            try { _mutex?.ReleaseMutex(); } catch { /* not owned */ }
            base.OnExit(e);
        }

        public static void LogError(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                File.AppendAllText(Path.Combine(Settings.Folder, "error.log"), $"[{DateTime.Now:u}] {ex}\r\n\r\n");
            }
            catch { /* nowhere to log */ }
        }
    }
}
