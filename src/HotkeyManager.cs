using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace ScreenInk
{
    /// <summary>
    /// System-wide hotkeys. "Global" keys are always active; "modal" keys (single letters,
    /// Esc, Ctrl+Z...) are only registered while you are drawing, so they never steal
    /// keystrokes from your other apps in mouse mode.
    /// </summary>
    public sealed class HotkeyManager : IDisposable
    {
        private sealed class Def
        {
            public int Id;
            public uint Mods;
            public Key Key;
            public bool Repeat;
            public bool Registered;
        }

        private readonly IntPtr _hwnd;
        private readonly HwndSource? _source;
        private readonly List<Def> _global = new List<Def>();
        private readonly List<Def> _modal = new List<Def>();
        private readonly Dictionary<int, Action> _actions = new Dictionary<int, Action>();
        private int _nextId = 0x2000;
        private bool _modalOn;

        public HotkeyManager(Window owner)
        {
            _hwnd = new WindowInteropHelper(owner).EnsureHandle();
            _source = HwndSource.FromHwnd(_hwnd);
            _source?.AddHook(Hook);
        }

        public bool AddGlobal(ModifierKeys mods, Key key, Action action)
        {
            var d = Make(mods, key, action, false);
            _global.Add(d);
            return Register(d);
        }

        public void AddModal(ModifierKeys mods, Key key, Action action, bool repeat = false)
        {
            var d = Make(mods, key, action, repeat);
            _modal.Add(d);
            if (_modalOn) Register(d);
        }

        public void SetModalEnabled(bool on)
        {
            if (on == _modalOn) return;
            _modalOn = on;
            foreach (var d in _modal)
            {
                if (on) Register(d); else Unregister(d);
            }
        }

        private Def Make(ModifierKeys mods, Key key, Action action, bool repeat)
        {
            var d = new Def { Id = _nextId++, Mods = ToNative(mods), Key = key, Repeat = repeat };
            _actions[d.Id] = action;
            return d;
        }

        private static uint ToNative(ModifierKeys m)
        {
            uint r = 0;
            if ((m & ModifierKeys.Alt) != 0) r |= NativeMethods.MOD_ALT;
            if ((m & ModifierKeys.Control) != 0) r |= NativeMethods.MOD_CONTROL;
            if ((m & ModifierKeys.Shift) != 0) r |= NativeMethods.MOD_SHIFT;
            if ((m & ModifierKeys.Windows) != 0) r |= NativeMethods.MOD_WIN;
            return r;
        }

        private bool Register(Def d)
        {
            if (d.Registered) return true;
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(d.Key);
            uint mods = d.Mods | (d.Repeat ? 0u : NativeMethods.MOD_NOREPEAT);
            d.Registered = NativeMethods.RegisterHotKey(_hwnd, d.Id, mods, vk);
            return d.Registered;
        }

        private void Unregister(Def d)
        {
            if (!d.Registered) return;
            NativeMethods.UnregisterHotKey(_hwnd, d.Id);
            d.Registered = false;
        }

        private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var action))
            {
                handled = true;
                try { action(); }
                catch (Exception ex) { App.LogError(ex); }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            foreach (var d in _global) Unregister(d);
            foreach (var d in _modal) Unregister(d);
            _source?.RemoveHook(Hook);
        }
    }
}
