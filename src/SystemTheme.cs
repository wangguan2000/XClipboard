using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace XClip
{
    internal static class SystemTheme
    {
        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const int WmSettingChange = 0x001A, WmThemeChanged = 0x031A;

        // Windows can give the desktop shell and applications different color modes.
        // Read the app preference, falling back to light on a missing or invalid value.
        internal static bool IsDark()
        {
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
            return msg == WmSettingChange || msg == WmThemeChanged;
        }

        internal static bool Resolve(int appearance, bool systemDark)
        {
            return appearance == 0 ? false : appearance == 1 ? true : systemDark;
        }
    }
}
