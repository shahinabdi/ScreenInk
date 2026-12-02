using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace ScreenInk
{
    /// <summary>Builds shapes as ordinary ink strokes, so they can be erased and undone like freehand ink.</summary>
    internal static class ShapeBuilder
    {
        public static StylusPointCollection Build(Tool tool, Point a, Point b, bool constrain, double penSize)
        {
            var pts = new List<Point>();

            switch (tool)
            {
                case Tool.Line:
                    if (constrain) b = Snap45(a, b);
                    pts.Add(a); pts.Add(b);
                    break;

                case Tool.Arrow:
                {
                    if (constrain) b = Snap45(a, b);
                    Vector v = b - a;
                    double len = v.Length;
                    if (len < 0.5) { pts.Add(a); pts.Add(b); break; }
                    v /= len;
                    double head = Math.Min(Math.Max(14, penSize * 4.5), len * 0.6);
                    double half = head * 0.55;
                    Point back = b - v * head;
                    var n = new Vector(-v.Y, v.X);
                    // single stroke: shaft, then both barbs
                    pts.Add(a); pts.Add(b);
                    pts.Add(back + n * half);
                    pts.Add(b);
                    pts.Add(back - n * half);
                    break;
                }

                case Tool.Rectangle:
                {
                    if (constrain) b = Square(a, b);
                    pts.Add(a);
                    pts.Add(new Point(b.X, a.Y));
                    pts.Add(b);
                    pts.Add(new Point(a.X, b.Y));
                    pts.Add(a);
                    break;
                }

                case Tool.Ellipse:
                {
                    if (constrain) b = Square(a, b);
                    double cx = (a.X + b.X) / 2, cy = (a.Y + b.Y) / 2;
                    double rx = Math.Abs(b.X - a.X) / 2, ry = Math.Abs(b.Y - a.Y) / 2;
                    // Ramanujan's perimeter approximation → roughly one point every 3 DIPs
                    double h = rx + ry < 1e-6 ? 0 : Math.Pow(rx - ry, 2) / Math.Pow(rx + ry, 2);
                    double perimeter = Math.PI * (rx + ry) * (1 + 3 * h / (10 + Math.Sqrt(4 - 3 * h)));
                    int n = (int)Math.Max(36, Math.Min(360, perimeter / 3));
                    for (int i = 0; i <= n; i++)
                    {
                        double t = 2 * Math.PI * i / n;
                        pts.Add(new Point(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)));
                    }
                    break;
                }

                default:
                    pts.Add(a); pts.Add(b);
                    break;
            }

            return new StylusPointCollection(pts);
        }

        private static Point Snap45(Point a, Point b)
        {
            Vector v = b - a;
            double len = v.Length;
            if (len < 1e-6) return b;
            double step = Math.PI / 4;
            double angle = Math.Round(Math.Atan2(v.Y, v.X) / step) * step;
            return new Point(a.X + len * Math.Cos(angle), a.Y + len * Math.Sin(angle));
        }

        private static Point Square(Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double d = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + (dx < 0 ? -d : d), a.Y + (dy < 0 ? -d : d));
        }
    }
}
