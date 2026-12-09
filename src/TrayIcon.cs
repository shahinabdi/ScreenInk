using System;
using WF = System.Windows.Forms;
using SD = System.Drawing;

namespace ScreenInk
{
    internal sealed class TrayIcon : IDisposable
    {
        private readonly WF.NotifyIcon _icon;

        public TrayIcon(App app)
        {
            var menu = new WF.ContextMenuStrip();
            menu.Items.Add("Draw / mouse\tCtrl+Shift+D", null, (s, e) => App.State.ToggleDraw());
            menu.Items.Add("Show / hide toolbar", null, (s, e) => app.ToggleToolbar());
            menu.Items.Add("Centre toolbar", null, (s, e) => app.CenterToolbar());
            menu.Items.Add("Hide / show everything\tCtrl+Shift+H", null, (s, e) => app.ToggleEverything());
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Clear all ink", null, (s, e) => app.ClearAll());
            menu.Items.Add("Take screenshot", null, (s, e) => app.TakeScreenshot());
            menu.Items.Add("Open screenshots folder", null, (s, e) => app.OpenScreenshotFolder());
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => app.ExitApp());

            _icon = new WF.NotifyIcon
            {
                Text = "ScreenInk – Ctrl+Shift+D to draw",
                Icon = LoadIcon(),
                ContextMenuStrip = menu,
                Visible = true,
            };
            _icon.MouseClick += (s, e) =>
            {
                if (e.Button == WF.MouseButtons.Left) app.ToggleToolbar();
            };
        }

        public void Notify(string title, string text, bool error = false)
        {
            try { _icon.ShowBalloonTip(3000, title, text, error ? WF.ToolTipIcon.Error : WF.ToolTipIcon.Info); }
            catch { /* notifications disabled */ }
        }

        private static SD.Icon LoadIcon()
        {
            try
            {
                var info = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico"));
                if (info != null) return new SD.Icon(info.Stream, new SD.Size(32, 32));
            }
            catch { /* fall back */ }
            return SD.SystemIcons.Application;
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
