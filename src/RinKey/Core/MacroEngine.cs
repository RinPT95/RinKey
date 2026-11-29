using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.Core;

public static class MacroEngine
{
    public static bool TryMatch(string typedWord, AppSettings settings, out string replacement)
    {
        replacement = string.Empty;
        if (!settings.MacroEnabled || string.IsNullOrEmpty(typedWord)) return false;

        MacroEntry? exact = null;
        MacroEntry? ci = null;

        lock (SettingsService.StateSyncRoot)
        {
            var macros = settings.Macros;
            for (int i = 0; i < macros.Count; i++)
            {
                var m = macros[i];
                if (!m.Enabled) continue;
                if (string.Equals(m.Trigger, typedWord, StringComparison.Ordinal))
                {
                    exact = m;
                    break;
                }
                if (ci == null && string.Equals(m.Trigger, typedWord, StringComparison.OrdinalIgnoreCase))
                {
                    ci = m;
                }
            }
        }

        if (exact != null)
        {
            replacement = exact.Replacement;
            return true;
        }

        if (ci != null)
        {
            if (typedWord.All(char.IsUpper) && typedWord.Length > 1)
                replacement = ci.Replacement.ToUpperInvariant();
            else if (char.IsUpper(typedWord[0]) && ci.Replacement.Length > 0)
                replacement = char.ToUpper(ci.Replacement[0]) + ci.Replacement.Substring(1);
            else
                replacement = ci.Replacement;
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
                sb.AppendLine($"{m.Trigger}:{escaped}");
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
            if (string.IsNullOrEmpty(line) || line.StartsWith(";")) continue;
            int idx = line.IndexOf(':');
            if (idx <= 0) continue;
            string trigger = line.Substring(0, idx).Trim();
            string rep = line.Substring(idx + 1).Replace("\\n", "\n");
            result.Add(new MacroEntry { Trigger = trigger, Replacement = rep, Enabled = true });
        }
        return result;
    }
}
