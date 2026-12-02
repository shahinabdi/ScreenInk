using System;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace ScreenInk
{
    /// <summary>Persisted to %AppData%\ScreenInk\settings.json.</summary>
    public sealed class Settings
    {
        public string Color { get; set; } = "#FFE53935";
        public double PenSize { get; set; } = 4;
        public double HighlighterSize { get; set; } = 22;
        public double EraserSize { get; set; } = 26;
        public bool Pressure { get; set; } = true;
        public bool Smoothing { get; set; } = true;
        public bool EraseByStroke { get; set; }
        public double? ToolbarLeft { get; set; }
        public double? ToolbarTop { get; set; }
        public bool ToolbarCollapsed { get; set; }

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenInk");

        private static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            }
            catch (Exception ex) { App.LogError(ex); }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) { App.LogError(ex); }
        }

        public void ApplyTo(InkState s)
        {
            try
            {
                if (ColorConverter.ConvertFromString(Color) is System.Windows.Media.Color c) s.Color = c;
            }
            catch { /* keep default */ }
            s.PenSize = PenSize;
            s.HighlighterSize = HighlighterSize;
            s.EraserSize = EraserSize;
            s.Pressure = Pressure;
            s.Smoothing = Smoothing;
            s.EraseByStroke = EraseByStroke;
        }

        public void CaptureFrom(InkState s)
        {
            Color = s.Color.ToString();
            PenSize = s.PenSize;
            HighlighterSize = s.HighlighterSize;
            EraserSize = s.EraserSize;
            Pressure = s.Pressure;
            Smoothing = s.Smoothing;
            EraseByStroke = s.EraseByStroke;
        }
    }
}
