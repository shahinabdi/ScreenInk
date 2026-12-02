using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using WF = System.Windows.Forms;

namespace ScreenInk
{
    public partial class ToolbarWindow : Window
    {
        private readonly InkState _s;
        private readonly UndoManager _u;
        private readonly List<RadioButton> _swatches = new List<RadioButton>();
        private readonly RadioButton[] _toolButtons;
        private bool _sync = true;

        private IntPtr _hwnd;
        private bool _dragging;
        private NativeMethods.POINT _dragCursor;
        private NativeMethods.RECT _dragWindow;

        public bool Collapsed { get; private set; }

        public ToolbarWindow(InkState state, UndoManager undo)
        {
            _s = state;
            _u = undo;
            InitializeComponent();

            for (int i = 0; i < InkState.Palette.Length; i++)
            {
                var rb = new RadioButton
                {
                    Style = (Style)FindResource("Swatch"),
                    Background = new SolidColorBrush(InkState.Palette[i]),
                    ToolTip = $"Colour  ({i + 1})",
                };
                rb.Checked += Swatch_Checked;
                ColorPanel.Children.Insert(ColorPanel.Children.Count - 1, rb);
                _swatches.Add(rb);
            }

            _toolButtons = new[]
            {
                ToolCursor, ToolPen, ToolHighlighter, ToolEraser,
                ToolLine, ToolArrow, ToolRectangle, ToolEllipse,
            };

            SourceInitialized += (s, e) =>
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                // Clicking the toolbar must not steal focus from PowerPoint, the browser, etc.
                NativeMethods.AddExStyle(_hwnd, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
            };

            PreviewMouseWheel += (s, e) =>
            {
                _s.StepSize(e.Delta > 0 ? 1 : -1);
                e.Handled = true;
            };

            _s.Changed += Sync;
            _u.Changed += SyncUndo;

            _sync = false;
            Sync();
            SyncUndo();
        }

        public IntPtr Handle => _hwnd;

        // ---------- placement ----------

        public void Place(double? left, double? top)
        {
            UpdateLayout();
            var wa = SystemParameters.WorkArea;
            double w = ActualWidth > 0 ? ActualWidth : 110;
            double h = ActualHeight > 0 ? ActualHeight : 500;

            double l = left ?? wa.Left + 4;
            double t = top ?? wa.Top + Math.Max(0, (wa.Height - h) / 2);

            double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
            l = Math.Max(vl, Math.Min(l, vr - w));
            t = Math.Max(vt, Math.Min(t, vb - Math.Min(h, 120)));

            Left = l;
            Top = t;
        }

        // ---------- state → UI ----------

        private void Sync()
        {
            _sync = true;
            try
            {
                string tool = _s.Tool.ToString();
                foreach (var rb in _toolButtons)
                    rb.IsChecked = (rb.Tag as string) == tool;

                foreach (var sw in _swatches)
                    sw.IsChecked = ((SolidColorBrush)sw.Background).Color == _s.Color;

                double size = _s.CurrentSize;
                SizeSlider.Value = size;
                SizeText.Text = $"{size:0.#} px";
                double d = Math.Max(2, Math.Min(30, size));
                SizePreview.Width = _s.Tool == Tool.Highlighter ? Math.Max(2, d / 3) : d;
                SizePreview.Height = d;
                SizePreview.Fill = new SolidColorBrush(_s.Tool == Tool.Eraser ? Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF) : _s.Color);

                ChkPressure.IsChecked = _s.Pressure;
                ChkSmoothing.IsChecked = _s.Smoothing;
                ChkEraseStroke.IsChecked = _s.EraseByStroke;

                var accent = (Brush)FindResource("AccentBrush");
                BoardBtn.Background = _s.Board != Board.None ? accent : Brushes.Transparent;

                HideBtn.Content = _s.InkVisible ? "" : "";
                HideBtn.Background = _s.InkVisible ? Brushes.Transparent : accent;

                DrawToggleBtn.Background = _s.IsDrawing ? accent : Brushes.Transparent;
            }
            finally
            {
                _sync = false;
            }
        }

        private void SyncUndo()
        {
            UndoBtn.IsEnabled = _u.CanUndo;
            RedoBtn.IsEnabled = _u.CanRedo;
        }

        // ---------- UI → state ----------

        private void Tool_Checked(object sender, RoutedEventArgs e)
        {
            if (_sync) return;
            if (sender is FrameworkElement fe && Enum.TryParse(fe.Tag as string, out Tool tool))
                _s.Tool = tool;
        }

        private void Swatch_Checked(object sender, RoutedEventArgs e)
        {
            if (_sync) return;
            if (sender is Control c && c.Background is SolidColorBrush b)
                _s.PickColor(b.Color);
        }

        private void CustomColor_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new WF.ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = System.Drawing.Color.FromArgb(_s.Color.R, _s.Color.G, _s.Color.B),
            };
            // Owned by the (top-most) toolbar so it appears above the overlay.
            if (dlg.ShowDialog(new Win32Owner(_hwnd)) == WF.DialogResult.OK)
                _s.PickColor(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
        }

        private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_sync) return;
            _s.CurrentSize = Math.Round(e.NewValue);
        }

        private void Option_Click(object sender, RoutedEventArgs e)
        {
            _s.Pressure = ChkPressure.IsChecked == true;
            _s.Smoothing = ChkSmoothing.IsChecked == true;
            _s.EraseByStroke = ChkEraseStroke.IsChecked == true;
        }

        private void Undo_Click(object sender, RoutedEventArgs e) => _u.Undo();
        private void Redo_Click(object sender, RoutedEventArgs e) => _u.Redo();
        private void Clear_Click(object sender, RoutedEventArgs e) => App.Current.ClearAll();
        private void Board_Click(object sender, RoutedEventArgs e) => _s.CycleBoard();
        private void Screenshot_Click(object sender, RoutedEventArgs e) => App.Current.TakeScreenshot();
        private void Hide_Click(object sender, RoutedEventArgs e) => _s.InkVisible = !_s.InkVisible;
        private void DrawToggle_Click(object sender, RoutedEventArgs e) => _s.ToggleDraw();
        private void OpenShots_Click(object sender, RoutedEventArgs e) => App.Current.OpenScreenshotFolder();
        private void Exit_Click(object sender, RoutedEventArgs e) => App.Current.ExitApp();

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OpenLink(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }

        private void Collapse_Click(object sender, RoutedEventArgs e) => SetCollapsed(!Collapsed);

        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            Body.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            ExpandBtn.Visibility = collapsed ? Visibility.Visible : Visibility.Collapsed;
            DrawToggleBtn.Visibility = collapsed ? Visibility.Visible : Visibility.Collapsed;
            if (collapsed) SettingsPanel.Visibility = Visibility.Collapsed;
        }

        // ---------- dragging (physical pixels, works across monitors with different DPI) ----------

        private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_hwnd == IntPtr.Zero) return;
            NativeMethods.GetCursorPos(out _dragCursor);
            NativeMethods.GetWindowRect(_hwnd, out _dragWindow);
            _dragging = true;
            Grip.CaptureMouse();
            e.Handled = true;
        }

        private void Grip_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            NativeMethods.GetCursorPos(out var p);
            NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST,
                _dragWindow.Left + p.X - _dragCursor.X,
                _dragWindow.Top + p.Y - _dragCursor.Y,
                0, 0, NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        private void Grip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragging = false;
            if (Grip.IsMouseCaptured) Grip.ReleaseMouseCapture();
        }

        private void Grip_LostMouseCapture(object sender, MouseEventArgs e) => _dragging = false;
    }
}
