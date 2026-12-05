using System;
using System.Collections.Generic;
using RinKey.Interop;
using RinKey.Models;

namespace RinKey.Core;

public enum InjectionStrategy
{
    FastDiffUnicode,
    BrowserAddressBarSafe,  // Chrome, Edge, Brave, Firefox, SFive, Arc (Omnibox inline-autocomplete safe!)
    SpreadsheetCellSafe,    // Excel, Excel Online, Google Sheets VN (Cell inline-autocomplete safe!)
    ElectronVsCodeSafe,     // VS Code, Cursor, Slack, Discord, Zalo
    MetroUwpSafe,           // Mail, OneNote, Messenger, Windows Terminal, Notepad Win11
    GameModeSafe,           // DirectX/Vulkan fullscreen & known games (scan-code backspace + atomic unicode)
    ClipboardAtomic         // Legacy apps (CorelDraw, MathType, MindManager, CHM)
}

public static class CompatibilityEngine
{
    private static readonly HashSet<string> BrowserExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome.exe", "msedge.exe", "brave.exe", "firefox.exe", "opera.exe",
        "vivaldi.exe", "coccoc.exe", "browser.exe", "sfive.exe", "arc.exe", "zen.exe"
    };

    private static readonly HashSet<string> ElectronExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Code.exe", "Code - Insiders.exe", "Cursor.exe", "Windsurf.exe",
        "Zalo.exe", "Discord.exe", "Slack.exe", "Notion.exe", "Obsidian.exe", "Telegram.exe"
    };

    private static readonly HashSet<string> MetroUwpExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplicationFrameHost.exe", "HxOutlook.exe", "ONENOTE.EXE", "Messenger.exe",
        "WindowsTerminal.exe", "Notepad.exe", "SearchHost.exe", "WinStore.App.exe",
        "MailApp.exe", "Facebook.exe", "WhatsApp.exe", "Microsoft.Photos.exe"
    };

    private static readonly HashSet<string> ProductivityNonGameExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "WINWORD.EXE", "EXCEL.EXE", "POWERPNT.EXE", "OUTLOOK.EXE",
        "AcroRd32.exe", "Acrobat.exe", "devenv.exe", "rider64.exe", "idea64.exe",
        "notepad++.exe", "sublime_text.exe", "Teams.exe", "ms-teams.exe", "RinKey.exe"
    };

    private static readonly HashSet<string> KnownGameExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "TslGame.exe", "GameApp.exe", "League of Legends.exe", "VALORANT-Win64-Shipping.exe",
        "cs2.exe", "csgo.exe", "dota2.exe", "GenshinImpact.exe", "StarRail.exe",
        "GTA5.exe", "RobloxPlayerBeta.exe", "javaw.exe", "Minecraft.Windows.exe",
        "steamwebhelper.exe", "Audition.exe", "crossfire.exe", "fc24.exe", "fc25.exe", "fifa.exe"
    };

    private static readonly HashSet<string> LegacyComplexExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "CorelDRW.exe", "MathType.exe", "MindManager.exe", "hh.exe"
    };

    public static bool IsBrowser(string processName) => BrowserExes.Contains(processName);

    public static bool IsMetroApp(string processName, string windowClass)
    {
        if (MetroUwpExes.Contains(processName)) return true;
        return windowClass.Equals("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase) ||
               windowClass.Equals("Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGame(string processName)
    {
        if (string.IsNullOrEmpty(processName)) return false;
        if (KnownGameExes.Contains(processName)) return true;

        // Fast skip for known browsers, editors, Office, shell, and CAD apps:
        // prevents slow Shell IPC (SHQueryUserNotificationState) and prevents fullscreen browser/YouTube/PowerPoint
        // from being misclassified as a D3D fullscreen game!
        if (BrowserExes.Contains(processName) ||
            ElectronExes.Contains(processName) ||
            MetroUwpExes.Contains(processName) ||
            ProductivityNonGameExes.Contains(processName) ||
            LegacyComplexExes.Contains(processName) ||
            CadFontEngine.IsAutoCad(processName) ||
            CadFontEngine.IsMicroStation(processName))
        {
            return false;
        }

        return NativeMethods.IsFullscreenGameRunning();
    }

    public static InjectionStrategy ResolveStrategy(string processName, string windowTitle, string windowClass, AppSettings settings)
    {
        if (string.IsNullOrEmpty(processName)) return InjectionStrategy.FastDiffUnicode;

        if (settings.FixExcelAndSheets)
        {
            if (processName.Equals("EXCEL.EXE", StringComparison.OrdinalIgnoreCase))
                return InjectionStrategy.SpreadsheetCellSafe;

            if (BrowserExes.Contains(processName) &&
                (windowTitle.Contains("Google Sheets", StringComparison.OrdinalIgnoreCase) ||
                 windowTitle.Contains("Google Trang tính", StringComparison.OrdinalIgnoreCase) ||
                 windowTitle.Contains("Excel", StringComparison.OrdinalIgnoreCase) ||
                 windowTitle.Contains(".xlsx", StringComparison.OrdinalIgnoreCase)))
            {
                return InjectionStrategy.SpreadsheetCellSafe;
            }
        }

        if (settings.FixBrowserAutocomplete && BrowserExes.Contains(processName))
            return InjectionStrategy.BrowserAddressBarSafe;

        if (settings.FixVsCodeAndElectron && ElectronExes.Contains(processName))
            return InjectionStrategy.ElectronVsCodeSafe;

        if (IsMetroApp(processName, windowClass))
            return InjectionStrategy.MetroUwpSafe;

        if (settings.UseClipboardFallbackForComplexApps || LegacyComplexExes.Contains(processName))
            return InjectionStrategy.ClipboardAtomic;

        if (settings.GameModeEnabled && IsGame(processName))
            return InjectionStrategy.GameModeSafe;

        return InjectionStrategy.FastDiffUnicode;
    }
}
