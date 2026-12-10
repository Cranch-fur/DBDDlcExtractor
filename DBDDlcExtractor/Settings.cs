﻿using System;

using Microsoft.Win32;

using LightWinUI3;






namespace DBDDlcExtractor
{
    /*
        * The theme and the language picked in the window, kept between runs in HKEY_CURRENT_USER\SOFTWARE\DBDDlcExtractor.
        * Everything else starts empty on every run.
    */
    public static class Settings
    {
        private const string keyPath = @"SOFTWARE\DBDDlcExtractor";


        /* Empty until a language was picked, the Windows language is used then. */
        public static string LanguageCode { get; private set; } = "";


        /* Null until a theme was picked, the Windows setting is followed then. */
        public static ThemeMode? Theme { get; private set; } = null;


        public static void Load()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    if (key == null)
                        return;

                    LanguageCode = Convert.ToString(key.GetValue("Language", ""));

                    ThemeMode theme;
                    string themeName = Convert.ToString(key.GetValue("Theme", ""));
                    if (Enum.TryParse(themeName, true, out theme) && Enum.IsDefined(typeof(ThemeMode), theme) && theme != ThemeMode.System)
                        Theme = theme;
                }
            }
            catch
            {
                /* An unreadable key is treated like a missing one. */
            }
        }


        public static void SetLanguage(string code)
        {
            if (code == LanguageCode)
                return;

            LanguageCode = code;
            Save("Language", code);
        }


        public static void SetTheme(ThemeMode theme)
        {
            if (Theme.HasValue && Theme.Value == theme)
                return;

            Theme = theme;
            Save("Theme", theme.ToString());
        }


        private static void Save(string name, string value)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    key.SetValue(name, value, RegistryValueKind.String);
                }
            }
            catch
            {
                /* A value that can't be written only costs the choice on the next run. */
            }
        }
    }
}
