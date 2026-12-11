using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.Core;

public static class MacroEngine
{
    private static readonly CultureInfo ViCulture = new("vi-VN");

    private sealed class MacroSnapshot
    {
        public readonly AppSettings SourceSettings;
        public readonly Dictionary<string, string> ExactMap;
        public readonly Dictionary<string, string> CaseInsensitiveMap;

        public MacroSnapshot(AppSettings src, Dictionary<string, string> exact, Dictionary<string, string> ci)
        {
            SourceSettings = src;
            ExactMap = exact;
            CaseInsensitiveMap = ci;
        }
    }

    private static volatile MacroSnapshot? _cachedSnapshot;

    /// <summary>Invalidates and rebuilds the O(1) lock-free macro lookup table whenever Macros change.</summary>
    public static void InvalidateCache(AppSettings? settings = null)
    {
        if (settings == null)
        {
            _cachedSnapshot = null;
            return;
        }
        _cachedSnapshot = BuildSnapshot(settings);
    }

    private static MacroSnapshot BuildSnapshot(AppSettings settings)
    {
        var exact = new Dictionary<string, string>(StringComparer.Ordinal);
        var ci = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        lock (SettingsService.StateSyncRoot)
        {
            var macros = settings.Macros;
            for (int i = 0; i < macros.Count; i++)
            {
                var m = macros[i];
                if (!m.Enabled || string.IsNullOrEmpty(m.Trigger)) continue;
                exact[m.Trigger] = m.Replacement;
                if (!ci.ContainsKey(m.Trigger))
                    ci[m.Trigger] = m.Replacement;
            }
        }
        return new MacroSnapshot(settings, exact, ci);
    }

    /// <summary>
    /// O(1) lock-free lookup on the WH_KEYBOARD_LL hook thread (never blocks on UI/disk JSON locks!).
    /// </summary>
    public static bool TryMatch(string typedWord, AppSettings settings, out string replacement, bool ignoreEnabledFlag = false)
    {
        replacement = string.Empty;
        if ((!ignoreEnabledFlag && !settings.MacroEnabled) || string.IsNullOrEmpty(typedWord)) return false;

        var snap = _cachedSnapshot;
        if (snap == null || !ReferenceEquals(snap.SourceSettings, settings))
        {
            snap = BuildSnapshot(settings);
            _cachedSnapshot = snap;
        }

        if (snap.ExactMap.TryGetValue(typedWord, out string? exactRep))
        {
            replacement = exactRep;
            return true;
        }

        if (snap.CaseInsensitiveMap.TryGetValue(typedWord, out string? ciRep))
        {
            bool allUpper = typedWord.Length > 1;
            if (allUpper)
            {
                for (int i = 0; i < typedWord.Length; i++)
                {
                    if (char.IsLetter(typedWord[i]) && !char.IsUpper(typedWord[i]))
                    {
                        allUpper = false;
                        break;
                    }
                }
            }

            if (allUpper)
                replacement = ciRep.ToUpper(ViCulture);
            else if (char.IsUpper(typedWord[0]) && ciRep.Length > 0)
                replacement = char.ToUpper(ciRep[0], ViCulture) + ciRep.Substring(1);
            else
                replacement = ciRep;

            return true;
        }

        return false;
    }

    public static void ExportToTextFile(string filePath, IEnumerable<MacroEntry> macros)
    {
        var sb = new StringBuilder();
        sb.AppendLine(";DO NOT DELETE THIS LINE*** version=1 ***");
        lock (SettingsService.StateSyncRoot)
        {
            foreach (var m in macros)
            {
                if (string.IsNullOrWhiteSpace(m.Trigger)) continue;
                string escaped = m.Replacement.Replace("\r\n", "\\n").Replace("\n", "\\n");
                string prefix = m.Enabled ? "" : "#!";
                sb.AppendLine($"{prefix}{m.Trigger}:{escaped}");
            }
        }
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }

    public static List<MacroEntry> ImportFromTextFile(string filePath)
    {
        var result = new List<MacroEntry>();
        foreach (string rawLine in File.ReadAllLines(filePath, Encoding.UTF8))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith(';') || (line.StartsWith('#') && !line.StartsWith("#!", StringComparison.Ordinal))) continue;

            bool enabled = true;
            if (line.StartsWith("#!", StringComparison.Ordinal))
            {
                enabled = false;
                line = line.Substring(2).TrimStart();
            }

            int idx = line.IndexOf('\t');
            if (idx <= 0) idx = line.IndexOf('=');
            if (idx <= 0) idx = line.IndexOf(':');
            if (idx <= 0) continue;
            string trigger = line.Substring(0, idx).Trim();
            if (string.IsNullOrEmpty(trigger)) continue;
            string rep = line.Substring(idx + 1).Replace("\\n", "\n").Replace("\\t", "\t");
            result.Add(new MacroEntry { Trigger = trigger, Replacement = rep, Enabled = enabled });
        }
        return result;
    }

    public static string GetMacroFilePath()
    {
        try
        {
            string exeDir = SystemService.GetApplicationDirectory();
            string besideExe = Path.Combine(exeDir, "RinKey_GoTat.txt");
            if (File.Exists(besideExe)) return besideExe;
            string testProbe = Path.Combine(exeDir, ".rinkey_write_probe");
            try { File.WriteAllText(testProbe, ""); File.Delete(testProbe); return besideExe; } catch { }
        }
        catch { }
        string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RinKey");
        Directory.CreateDirectory(appData);
        return Path.Combine(appData, "RinKey_GoTat.txt");
    }

    public static void SyncFromExternalFileIfPresent(AppSettings settings)
    {
        try
        {
            string path = GetMacroFilePath();
            if (!File.Exists(path)) { SaveToExternalFile(settings); return; }
            var loaded = ImportFromTextFile(path);
            if (loaded.Count > 0)
            {
                lock (SettingsService.StateSyncRoot)
                {
                    foreach (var m in loaded)
                    {
                        if (!settings.Macros.Exists(x => x.Trigger.Equals(m.Trigger, StringComparison.OrdinalIgnoreCase)))
                            settings.Macros.Add(m);
                    }
                }
                InvalidateCache(settings);
            }
        }
        catch { }
    }

    public static void SaveToExternalFile(AppSettings settings)
    {
        try
        {
            string path = GetMacroFilePath();
            var sb = new StringBuilder();
            sb.AppendLine("# RinKey_GoTat.txt (UTF-8) — Định dạng: tu_viet_tat<TAB>noi_dung_thay_the");
            lock (SettingsService.StateSyncRoot)
            {
                foreach (var m in settings.Macros)
                {
                    if (string.IsNullOrWhiteSpace(m.Trigger)) continue;
                    string escaped = m.Replacement.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\t", "\\t");
                    string prefix = m.Enabled ? "" : "#!";
                    sb.AppendLine($"{prefix}{m.Trigger}\t{escaped}");
                }
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
        catch { }
    }
}
