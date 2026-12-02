using System;
using System.Collections.Generic;
using System.Windows.Ink;
using System.Windows.Media;

namespace ScreenInk
{
    public enum Tool { Cursor, Pen, Highlighter, Eraser, Line, Arrow, Rectangle, Ellipse }

    public enum Board { None, White, Black }

    /// <summary>Single source of truth for the current tool, colour, sizes and options.</summary>
    public sealed class InkState
    {
        public const double MinSize = 1;
        public const double MaxSize = 80;

        public static readonly Color[] Palette =
        {
            Color.FromRgb(0xE5, 0x39, 0x35), // red
            Color.FromRgb(0xFB, 0x8C, 0x00), // orange
            Color.FromRgb(0xFD, 0xD8, 0x35), // yellow
            Color.FromRgb(0x43, 0xA0, 0x47), // green
            Color.FromRgb(0x1E, 0x88, 0xE5), // blue
            Color.FromRgb(0x8E, 0x24, 0xAA), // purple
            Color.FromRgb(0x00, 0x00, 0x00), // black
            Color.FromRgb(0xFF, 0xFF, 0xFF), // white
        };

        public event Action? Changed;

        private Tool _tool = Tool.Cursor;
        private Color _color = Palette[0];
        private double _penSize = 4, _highlighterSize = 22, _eraserSize = 26;
        private bool _pressure = true, _smoothing = true, _eraseByStroke;
        private Board _board = Board.None;
        private bool _inkVisible = true;

        public Tool LastDrawTool { get; private set; } = Tool.Pen;

        public Tool Tool
        {
            get => _tool;
            set
            {
                if (_tool == value) return;
                _tool = value;
                if (value != Tool.Cursor)
                {
                    LastDrawTool = value;
                    _inkVisible = true; // picking a drawing tool always shows the ink
                }
                Raise();
            }
        }

        public Color Color { get => _color; set => Set(ref _color, value); }
        public double PenSize { get => _penSize; set => Set(ref _penSize, Clamp(value)); }
        public double HighlighterSize { get => _highlighterSize; set => Set(ref _highlighterSize, Clamp(value)); }
        public double EraserSize { get => _eraserSize; set => Set(ref _eraserSize, Clamp(value)); }
        public bool Pressure { get => _pressure; set => Set(ref _pressure, value); }
        public bool Smoothing { get => _smoothing; set => Set(ref _smoothing, value); }
        public bool EraseByStroke { get => _eraseByStroke; set => Set(ref _eraseByStroke, value); }
        public Board Board { get => _board; set => Set(ref _board, value); }

        public bool InkVisible
        {
            get => _inkVisible;
            set
            {
                if (_inkVisible == value) return;
                _inkVisible = value;
                if (!value) _tool = Tool.Cursor; // can't draw on hidden ink
                Raise();
            }
        }

        public bool IsDrawing => _tool != Tool.Cursor;

        public bool IsShapeTool => _tool is Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse;

        /// <summary>Size of whatever tool is active (pen size is used for shapes and cursor mode).</summary>
        public double CurrentSize
        {
            get => _tool switch
            {
                Tool.Highlighter => _highlighterSize,
                Tool.Eraser => _eraserSize,
                _ => _penSize,
            };
            set
            {
                switch (_tool)
                {
                    case Tool.Highlighter: HighlighterSize = value; break;
                    case Tool.Eraser: EraserSize = value; break;
                    default: PenSize = value; break;
                }
            }
        }

        public void StepSize(int direction)
        {
            double s = CurrentSize;
            double step = Math.Max(1, Math.Round(s * 0.12));
            CurrentSize = s + direction * step;
        }

        /// <summary>Choosing a colour while in mouse/eraser mode switches back to a drawing tool.</summary>
        public void PickColor(Color c)
        {
            Color = c;
            if (_tool is Tool.Cursor or Tool.Eraser)
                Tool = LastDrawTool is Tool.Eraser or Tool.Cursor ? Tool.Pen : LastDrawTool;
        }

        public void ToggleDraw() => Tool = IsDrawing ? Tool.Cursor : LastDrawTool;

        public void ToggleBoard(Board b)
        {
            Board = _board == b ? Board.None : b;
            if (_board != Board.None && !IsDrawing) Tool = LastDrawTool;
        }

        public void CycleBoard()
        {
            Board = _board switch { Board.None => Board.White, Board.White => Board.Black, _ => Board.None };
            if (_board != Board.None && !IsDrawing) Tool = LastDrawTool;
        }

        public DrawingAttributes CreateAttributes()
        {
            if (_tool == Tool.Highlighter)
            {
                return new DrawingAttributes
                {
                    Color = _color,
                    IsHighlighter = true,
                    StylusTip = StylusTip.Rectangle,
                    Width = Math.Max(1, _highlighterSize / 3),
                    Height = _highlighterSize,
                    IgnorePressure = true,
                    FitToCurve = _smoothing,
                };
            }

            return new DrawingAttributes
            {
                Color = _color,
                StylusTip = StylusTip.Ellipse,
                Width = _penSize,
                Height = _penSize,
                IgnorePressure = !_pressure,
                FitToCurve = _smoothing,
            };
        }

        /// <summary>Shapes keep sharp corners and a uniform width.</summary>
        public DrawingAttributes CreateShapeAttributes() => new DrawingAttributes
        {
            Color = _color,
            StylusTip = StylusTip.Ellipse,
            Width = _penSize,
            Height = _penSize,
            IgnorePressure = true,
            FitToCurve = false,
        };

        private static double Clamp(double v) => Math.Max(MinSize, Math.Min(MaxSize, Math.Round(v, 1)));

        private void Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            Raise();
        }

        private void Raise() => Changed?.Invoke();
    }
}
