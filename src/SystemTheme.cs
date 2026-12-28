using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace XClip
{
    internal sealed class SystemTheme : IDisposable
    {
        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const int WmSettingChange = 0x001A, WmThemeChanged = 0x031A,
            WmSysColorChange = 0x0015, WmDwmColorizationColorChanged = 0x0320;
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        readonly UISettings colors;
        Action changed;

        internal SystemTheme()
        {
            try { colors = new UISettings(); }
            catch (Exception) { } // The shell may be unavailable during sign-in.
        }

        internal Color Accent()
        {
            if (SystemParameters.HighContrast) return SystemColors.HighlightColor;
            if (colors != null)
            {
                try
                {
                    var color = colors.GetColorValue(UIColorType.Accent);
                    if (color.A != 0) return Color.FromRgb(color.R, color.G, color.B);
                }
                catch (Exception) { } // Fall back to the G1 blue.
            }
            return Color.FromRgb(0, 120, 212);
        }

        internal void Listen(Action refresh)
        {
            if (colors == null || changed != null) return;
            changed = refresh;
            try { colors.ColorValuesChanged += OnColorsChanged; }
            catch (Exception) { changed = null; } // Window messages still work.
        }

        void OnColorsChanged(UISettings sender, object args)
        {
            // WinRT may call us on a worker thread, including during shutdown.
            if (dispatcher.HasShutdownStarted) return;
            try
            {
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                    if (changed != null) changed();
                }));
            }
            catch (InvalidOperationException) { }
        }

        public void Dispose()
        {
            if (changed == null) return;
            changed = null;
            try { colors.ColorValuesChanged -= OnColorsChanged; }
            catch (Exception) { }
        }

        // Windows can give the desktop shell and applications different color modes.
        // Read the app preference, falling back to light on a missing or invalid value.
        internal static bool IsDark()
        {
            if (SystemParameters.HighContrast)
            {
                var background = SystemColors.WindowColor;
                return background.R * 299 + background.G * 587 + background.B * 114 < 128000;
            }
            try {
                using (var key = Registry.CurrentUser.OpenSubKey(Personalize, false)) {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme",
                        null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    return value is int && (int)value == 0;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (SecurityException) { return false; }
        }

        internal static bool IsChange(int msg)
        {
            return msg == WmSettingChange || msg == WmThemeChanged ||
                msg == WmSysColorChange || msg == WmDwmColorizationColorChanged;
        }

        internal static bool Resolve(int appearance, bool systemDark)
        {
            return appearance == 0 ? false : appearance == 1 ? true : systemDark;
        }
    }
}
