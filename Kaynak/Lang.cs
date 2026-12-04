using System;
using System.Globalization;
using Microsoft.Win32;

namespace NovaLight
{
    // Interface language. Texts are written inline as L.T("Türkçe", "English") so each pair stays next to its use.
    // Order of choice: the setting saved in the app, the language picked in the installer, the Windows display language.
    internal static class L
    {
        internal const string Turkish = "tr", English = "en";
        internal static string Current = Turkish;
        internal static bool IsEnglish { get { return Current == English; } }

        internal static string T(string turkish, string english) { return IsEnglish ? english : turkish; }
        internal static string F(string turkish, string english, params object[] args) { return String.Format(T(turkish, english), args); }
        // Turkish writes the percent sign first (%25), English after (25%).
        internal static string Pct(int value) { return IsEnglish ? value + "%" : "%" + value; }

        internal static void Initialize(string saved)
        {
            Current = Normalize(saved) ?? Normalize(InstallerChoice()) ?? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? Turkish : English);
        }

        internal static string Normalize(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim().ToLowerInvariant();
            if (value == Turkish || value == "turkish") return Turkish;
            if (value == English || value == "english") return English;
            return null;
        }

        // Written by the setup (HKLM\SOFTWARE\NOVA Control, Language = turkish | english).
        static string InstallerChoice()
        {
            try { return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\NOVA Control", "Language", null) as string; }
            catch (Exception) { return null; }
        }
    }
}
