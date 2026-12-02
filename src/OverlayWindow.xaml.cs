using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ScreenInk
{
    /// <summary>
    /// A transparent, always-on-top ink surface covering exactly one monitor.
    /// One overlay per monitor keeps the ink pixel-accurate with mixed DPI scaling.
    /// </summary>
    public partial class OverlayWindow : Window
    {
        // Alpha 1/255: invisible, but still catches pen/mouse input (alpha 0 pixels click through).
        private static readonly Brush InputCatcher = Frozen(new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)));
        private static readonly Brush WhiteBoardBrush = Frozen(new SolidColorBrush(Colors.White));
        private static readonly Brush BlackBoardBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x22)));

        private readonly InkState _state;
        private readonly UndoManager _undo;
        private IntPtr _hwnd;
        private Stroke? _preview;
        private Point _shapeStart;

        /// <summary>Monitor bounds in physical pixels.</summary>
        public System.Drawing.Rectangle ScreenBounds { get; set; }

        public OverlayWindow(InkState state, UndoManager undo, System.Drawing.Rectangle bounds)
        {
            _state = state;
            _undo = undo;
            ScreenBounds = bounds;

            InitializeComponent();

            // Approximate placement; corrected in physical pixels once the HWND exists.
            Left = bounds.X; Top = bounds.Y; Width = bounds.Width; Height = bounds.Height;

            // Pen/touch: no press-and-hold right-click circle, no flicks, no tap ripples → no lag, no stray input.
            foreach (DependencyObject d in new DependencyObject[] { this, Ink })
            {
                Stylus.SetIsPressAndHoldEnabled(d, false);
                Stylus.SetIsFlicksEnabled(d, false);
                Stylus.SetIsTapFeedbackEnabled(d, false);
                Stylus.SetIsTouchFeedbackEnabled(d, false);
            }

            Ink.PreviewMouseLeftButtonDown += OnPointerDown;
            Ink.PreviewMouseMove += OnPointerMove;
            Ink.PreviewMouseLeftButtonUp += OnPointerUp;
            Ink.LostMouseCapture += OnLostCapture;
            PreviewMouseWheel += OnWheel;

            SourceInitialized += OnSourceInitialized;
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(EnsureBounds));

            _state.Changed += ApplyState;
            Closed += (s, e) => _state.Changed -= ApplyState;

            ApplyState();
        }

        public IntPtr Handle => _hwnd;

        private static Brush Frozen(Brush b) { b.Freeze(); return b; }

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            // Never take focus from the app you are presenting; hide from Alt+Tab.
            NativeMethods.AddExStyle(_hwnd, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
            EnsureBounds();
            ApplyState();
        }

        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(NativeMethods.MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        /// <summary>Pin the window to the monitor using physical pixels (DPI-exact).</summary>
        public void EnsureBounds()
        {
            if (_hwnd == IntPtr.Zero) return;
            var b = ScreenBounds;
            NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height, NativeMethods.SWP_NOACTIVATE);
        }

        private void ApplyState()
        {
            bool drawing = _state.IsDrawing;

            // Mouse mode = fully click-through.
            if (_hwnd != IntPtr.Zero)
            {
                long ex = NativeMethods.GetExStyle(_hwnd);
                long wanted = drawing ? ex & ~NativeMethods.WS_EX_TRANSPARENT : ex | NativeMethods.WS_EX_TRANSPARENT;
                if (wanted != ex) NativeMethods.SetExStyle(_hwnd, wanted);
            }

            Ink.Background = _state.Board switch
            {
                Board.White => WhiteBoardBrush,
                Board.Black => BlackBoardBrush,
                _ => drawing ? InputCatcher : Brushes.Transparent,
            };

            Ink.DefaultDrawingAttributes = _state.CreateAttributes();

            InkCanvasEditingMode eraseMode = _state.EraseByStroke
                ? InkCanvasEditingMode.EraseByStroke
                : InkCanvasEditingMode.EraseByPoint;

            InkCanvasEditingMode mode;
            switch (_state.Tool)
            {
                case Tool.Pen:
                case Tool.Highlighter:
                    mode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Eraser:
                    mode = eraseMode;
                    // EraserShape only refreshes when the editing mode changes.
                    Ink.EditingMode = InkCanvasEditingMode.None;
                    Ink.EraserShape = new EllipseStylusShape(_state.EraserSize, _state.EraserSize);
                    break;
                default:
                    mode = InkCanvasEditingMode.None;
                    break;
            }
            Ink.EditingMode = mode;
            Ink.EditingModeInverted = eraseMode; // the eraser end of a pen always erases

            Ink.UseCustomCursor = _state.IsShapeTool;
            Ink.Cursor = _state.IsShapeTool ? Cursors.Cross : null;

            if (_state.InkVisible)
            {
                if (!IsVisible) Show();
            }
            else if (IsVisible)
            {
                Hide();
            }
        }

        // ---------- gestures, shapes ----------

        private void OnPointerDown(object sender, MouseButtonEventArgs e)
        {
            _undo.BeginGroup();
            if (!_state.IsShapeTool) return;

            _shapeStart = e.GetPosition(Ink);
            _preview = new Stroke(
                ShapeBuilder.Build(_state.Tool, _shapeStart, _shapeStart, false, _state.PenSize),
                _state.CreateShapeAttributes());
            using (_undo.Suspend()) Ink.Strokes.Add(_preview);
            Ink.CaptureMouse();
            e.Handled = true;
        }

        private void OnPointerMove(object sender, MouseEventArgs e)
        {
            if (_preview == null) return;
            _preview.StylusPoints = ShapeBuilder.Build(
                _state.Tool, _shapeStart, e.GetPosition(Ink), NativeMethods.IsShiftDown, _state.PenSize);
        }

        private void OnPointerUp(object sender, MouseButtonEventArgs e)
        {
            if (_preview != null)
            {
                FinishShape(e.GetPosition(Ink));
                e.Handled = true;
            }
            _undo.EndGroup();
            App.Current.RaiseToolbar();
        }

        private void OnLostCapture(object sender, MouseEventArgs e)
        {
            if (_preview != null) FinishShape(Mouse.GetPosition(Ink));
        }

        private void FinishShape(Point end)
        {
            var preview = _preview;
            _preview = null;
            if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();

            using (_undo.Suspend())
            {
                if (preview != null && Ink.Strokes.Contains(preview)) Ink.Strokes.Remove(preview);
            }

            if ((end - _shapeStart).Length < 2) return; // a click, not a drag

            var points = ShapeBuilder.Build(_state.Tool, _shapeStart, end, NativeMethods.IsShiftDown, _state.PenSize);
            Ink.Strokes.Add(new Stroke(points, _state.CreateShapeAttributes()));
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_state.IsDrawing) return;
            _state.StepSize(e.Delta > 0 ? 1 : -1);
            e.Handled = true;
        }
    }
}
