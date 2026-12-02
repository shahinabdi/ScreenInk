using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Ink;

namespace ScreenInk
{
    /// <summary>
    /// One undo history shared by every monitor's canvas. Changes made during a single
    /// pen-down → pen-up gesture (e.g. a partial erase that splits many strokes) are
    /// grouped so one Ctrl+Z reverts the whole gesture.
    /// </summary>
    public sealed class UndoManager
    {
        private const int Limit = 500;

        private sealed class Change
        {
            public Change(InkCanvas canvas, StrokeCollection added, StrokeCollection removed)
            {
                Canvas = canvas; Added = added; Removed = removed;
            }
            public InkCanvas Canvas { get; }
            public StrokeCollection Added { get; }
            public StrokeCollection Removed { get; }
        }

        private sealed class Entry
        {
            public List<Change> Changes { get; } = new List<Change>();
        }

        private readonly List<Entry> _undo = new List<Entry>();
        private readonly Stack<Entry> _redo = new Stack<Entry>();
        private Entry? _group;
        private int _suspended;

        public event Action? Changed;

        public bool CanUndo => _undo.Count > 0 || (_group != null && _group.Changes.Count > 0);
        public bool CanRedo => _redo.Count > 0;

        public void Attach(InkCanvas canvas)
        {
            canvas.Strokes.StrokesChanged += (s, e) => Record(canvas, e);
        }

        public IDisposable Suspend()
        {
            _suspended++;
            return new Releaser(() => _suspended--);
        }

        public void BeginGroup()
        {
            EndGroup();
            _group = new Entry();
        }

        public void EndGroup()
        {
            var g = _group;
            _group = null;
            if (g != null && g.Changes.Count > 0) Push(g);
        }

        public void Clear()
        {
            _group = null;
            _undo.Clear();
            _redo.Clear();
            Changed?.Invoke();
        }

        private void Record(InkCanvas canvas, StrokeCollectionChangedEventArgs e)
        {
            if (_suspended > 0) return;
            if (e.Added.Count == 0 && e.Removed.Count == 0) return;

            var change = new Change(canvas, new StrokeCollection(e.Added), new StrokeCollection(e.Removed));
            if (_group != null)
            {
                _group.Changes.Add(change);
                if (_redo.Count > 0) { _redo.Clear(); Changed?.Invoke(); }
            }
            else
            {
                var entry = new Entry();
                entry.Changes.Add(change);
                Push(entry);
            }
        }

        private void Push(Entry entry)
        {
            _undo.Add(entry);
            if (_undo.Count > Limit) _undo.RemoveAt(0);
            _redo.Clear();
            Changed?.Invoke();
        }

        public void Undo()
        {
            EndGroup();
            if (_undo.Count == 0) return;
            var entry = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);

            using (Suspend())
            {
                for (int i = entry.Changes.Count - 1; i >= 0; i--)
                {
                    var c = entry.Changes[i];
                    RemoveAll(c.Canvas, c.Added);
                    AddAll(c.Canvas, c.Removed);
                }
            }
            _redo.Push(entry);
            Changed?.Invoke();
        }

        public void Redo()
        {
            EndGroup();
            if (_redo.Count == 0) return;
            var entry = _redo.Pop();

            using (Suspend())
            {
                foreach (var c in entry.Changes)
                {
                    RemoveAll(c.Canvas, c.Removed);
                    AddAll(c.Canvas, c.Added);
                }
            }
            _undo.Add(entry);
            Changed?.Invoke();
        }

        private static void RemoveAll(InkCanvas canvas, StrokeCollection strokes)
        {
            foreach (var s in strokes)
                if (canvas.Strokes.Contains(s)) canvas.Strokes.Remove(s);
        }

        private static void AddAll(InkCanvas canvas, StrokeCollection strokes)
        {
            foreach (var s in strokes)
                if (!canvas.Strokes.Contains(s)) canvas.Strokes.Add(s);
        }

        private sealed class Releaser : IDisposable
        {
            private Action? _onDispose;
            public Releaser(Action onDispose) { _onDispose = onDispose; }
            public void Dispose() { _onDispose?.Invoke(); _onDispose = null; }
        }
    }
}
