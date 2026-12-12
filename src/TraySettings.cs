using System;
using System.IO;
using Microsoft.Win32;

namespace AppleMagicBatteryTray
{
    enum AppLanguage { System, English, Russian }

    sealed class TraySettings
    {
        // Keep the existing registry entry across application renames.
        const string StartupEntryName = "TrayBattery";
        readonly string preferencesPath;
        readonly string runPath;
        readonly string command;

        public TraySettings(string executable, string preferencesPath = @"Software\TrayBattery",
            string runPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
        {
            this.preferencesPath = preferencesPath;
            this.runPath = runPath;
            command = "\"" + Path.GetFullPath(executable) + "\"";
        }

        public AppLanguage ReadLanguage()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(preferencesPath))
            {
                switch (key == null ? null : key.GetValue("Language") as string)
                {
                    case "en": return AppLanguage.English;
                    case "ru": return AppLanguage.Russian;
                    default: return AppLanguage.System;
                }
            }
        }

        public void SaveLanguage(AppLanguage language)
        {
            string value = language == AppLanguage.English ? "en" : language == AppLanguage.Russian ? "ru" : "system";
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(preferencesPath))
                key.SetValue("Language", value, RegistryValueKind.String);
        }

        public bool ReadStartup()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runPath))
                return key != null && !String.IsNullOrWhiteSpace(key.GetValue(StartupEntryName) as string);
        }

        public void SaveStartup(bool enabled)
        {
            if (enabled)
            {
                if (command.Length > 260) throw new PathTooLongException();
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(runPath))
                    key.SetValue(StartupEntryName, command, RegistryValueKind.String);
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runPath, true))
                    if (key != null) key.DeleteValue(StartupEntryName, false);
            }
        }
    }
}
