using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using RinKey.Models;

namespace RinKey.Services;

public static class SettingsService
{
    private static readonly string AppDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RinKey");
    private static readonly string SettingsPath = Path.Combine(AppDataFolder, "settings.json");
    private static readonly string BackupPath = Path.Combine(AppDataFolder, "settings.json.bak");

    /// <summary>Global synchronization lock protecting AppSettings collections across UI, Hook, and Timer threads.</summary>
    public static readonly object StateSyncRoot = new();

    private static readonly object TimerLock = new();
    private static Timer? _debounceTimer;
    private static AppSettings? _pendingSettings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static AppSettings Load()
    {
        Directory.CreateDirectory(AppDataFolder);

        // Try primary settings.json first; if corrupted (e.g., sudden power outage), auto-recover from .bak!
        var loaded = TryDeserializeFile(SettingsPath) ?? TryDeserializeFile(BackupPath);
        if (loaded != null)
        {
            NormalizeLoadedSettings(loaded);
            Core.MacroEngine.InvalidateCache(loaded);
            return loaded;
        }

        var fresh = new AppSettings();
        Core.MacroEngine.InvalidateCache(fresh);
        return fresh;
    }

    private static AppSettings? TryDeserializeFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            var app = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (app != null && !json.Contains("\"EvRestoreHotkey\"", StringComparison.OrdinalIgnoreCase))
            {
                // Seamless v2.8.2 -> v2.8.3 upgrade: if ToggleEvHotkey was v2.8.2's default Alt+Z,
                // move Alt+Z to EvRestoreHotkey and restore Ctrl+Shift as primary ToggleEvHotkey so BOTH work!
                if (app.ToggleEvHotkey != null && !app.ToggleEvHotkey.Ctrl && !app.ToggleEvHotkey.Shift &&
                    app.ToggleEvHotkey.Alt && !app.ToggleEvHotkey.Win && app.ToggleEvHotkey.VirtualKey == 0x5A)
                {
                    app.ToggleEvHotkey = new HotkeyBinding { Ctrl = true, Shift = true, VirtualKey = 0 };
                    app.EvRestoreHotkey = new HotkeyBinding { Alt = true, VirtualKey = 0x5A };
                }
            }
            return app;
        }
        catch
        {
            return null;
        }
    }

    private static void NormalizeLoadedSettings(AppSettings loaded)
    {
        loaded.Macros ??= new();
        loaded.AppRules ??= new();
        loaded.CustomKeys ??= new();
        loaded.ToggleEvHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, VirtualKey = 0 };
        loaded.EvRestoreHotkey ??= new HotkeyBinding { Alt = true, VirtualKey = 0x5A };
        loaded.RestoreWordHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, VirtualKey = 0x20 };
        loaded.ToggleMechanismHotkey ??= new HotkeyBinding { Shift = true, Alt = true, VirtualKey = 0 };
        loaded.FunctionHotkeys ??= new FunctionHotkeysConfig();
        loaded.Cad ??= new CadSettings();
        loaded.PhraseFixHotkey ??= new HotkeyBinding { Ctrl = true, VirtualKey = 0x20 };
        loaded.ConvertSelectionHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, VirtualKey = 0x78 };
        loaded.RemoteShortcutHotkey ??= new HotkeyBinding { Ctrl = true, Shift = true, VirtualKey = 0x4D };
        loaded.RestoreExceptions ??= string.Empty;
        loaded.RemoteAppProcesses ??= "mstsc.exe, ultraviewer_desktop.exe, ultraviewer.exe, anydesk.exe, teamviewer.exe, rustdesk.exe, vncviewer.exe, msrdc.exe";
        if (string.IsNullOrWhiteSpace(loaded.UpdateManifestUrl) ||
            loaded.UpdateManifestUrl.Contains("rinkey-vn/rinkey", StringComparison.OrdinalIgnoreCase) ||
            loaded.UpdateManifestUrl.Contains("duytien19952009-byte/RinKey", StringComparison.OrdinalIgnoreCase))
        {
            loaded.UpdateManifestUrl = "https://api.github.com/repos/RinPT95/RinKey/releases/latest";
        }

        loaded.VietnameseIconColorHex = loaded.TrayIconPreset switch
        {
            TrayColorPreset.Blue => "#0EA5E9",
            TrayColorPreset.Red => "#EF4444",
            _ => "#10B981"
        };
        loaded.EnglishIconColorHex = loaded.TrayIconPreset == TrayColorPreset.Red ? "#475569" : "#EF4444";

        loaded.Cad.ClipboardPasteDelayMs = Math.Clamp(loaded.Cad.ClipboardPasteDelayMs, 0, 120);

        var ciMap = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        if (loaded.RememberedAppStates != null)
        {
            foreach (var kv in loaded.RememberedAppStates)
                ciMap[kv.Key] = kv.Value;
        }
        loaded.RememberedAppStates = ciMap;
    }

    /// <summary>Debounced background save (zero latency on keyboard hook / UI thread).</summary>
    public static void SaveDebounced(AppSettings settings, int delayMs = 350)
    {
        lock (TimerLock)
        {
            _pendingSettings = settings;
            if (_debounceTimer == null)
            {
                _debounceTimer = new Timer(_ => FlushPending(), null, delayMs, Timeout.Infinite);
            }
            else
            {
                _debounceTimer.Change(delayMs, Timeout.Infinite);
            }
        }
    }

    public static void FlushPending()
    {
        AppSettings? toSave;
        lock (TimerLock)
        {
            toSave = _pendingSettings;
            _pendingSettings = null;
        }
        if (toSave != null) Save(toSave);
    }

    private static long _serializeSeq;
    private static long _lastWrittenSeq;

    public static void Save(AppSettings settings)
    {
        Core.MacroEngine.InvalidateCache(settings);
        string json;
        long seq;
        // Serialize under StateSyncRoot so concurrent UI/Hook edits NEVER throw "Collection was modified"!
        lock (StateSyncRoot)
        {
            try
            {
                json = JsonSerializer.Serialize(settings, JsonOptions);
                seq = ++_serializeSeq;
            }
            catch
            {
                return;
            }
        }

        lock (TimerLock)
        {
            if (seq < _lastWrittenSeq) return;
            try
            {
                Directory.CreateDirectory(AppDataFolder);
                string tempPath = SettingsPath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(SettingsPath))
                {
                    try { File.Copy(SettingsPath, BackupPath, overwrite: true); } catch { }
                }
                File.Move(tempPath, SettingsPath, overwrite: true);
                _lastWrittenSeq = seq;
            }
            catch { }
        }
    }
}
