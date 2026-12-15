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
        "chrome.exe", "msedge.exe", "brave.exe", "firefox.exe", "opera.exe", "opera_gx.exe",
        "neon.exe", "comet.exe", "vivaldi.exe", "coccoc.exe", "browser.exe", "sfive.exe",
        "arc.exe", "zen.exe", "centbrowser.exe", "thorium.exe", "yandex.exe", "whale.exe",
        "maxthon.exe", "waterfox.exe", "floorp.exe", "librewolf.exe", "iron.exe", "slimjet.exe"
    };

    private static readonly HashSet<string> ElectronExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Code.exe", "Code - Insiders.exe", "Cursor.exe", "Windsurf.exe",
        "Zalo.exe", "ZaloCall.exe", "Discord.exe", "Slack.exe", "Notion.exe", "Obsidian.exe", "Telegram.exe",
        "Viber.exe", "Skype.exe", "Line.exe", "WeChat.exe", "Signal.exe",
        "ChatGPT.exe", "Claude.exe", "Perplexity.exe", "CapCut.exe", "Canva.exe", "Figma.exe", "Lark.exe"
    };

    private static readonly HashSet<string> MetroUwpExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplicationFrameHost.exe", "HxOutlook.exe", "ONENOTE.EXE", "Messenger.exe",
        "WindowsTerminal.exe", "Notepad.exe", "SearchHost.exe", "WinStore.App.exe",
        "MailApp.exe", "Facebook.exe", "WhatsApp.exe", "WhatsApp.Root.exe", "Microsoft.Photos.exe"
    };

    private static readonly HashSet<string> ChatAndMessagingExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Zalo.exe", "ZaloCall.exe", "Messenger.exe", "Facebook.exe", "WhatsApp.exe", "WhatsApp.Root.exe",
        "Telegram.exe", "Viber.exe", "Skype.exe", "Discord.exe", "Slack.exe", "Teams.exe", "ms-teams.exe",
        "Lark.exe", "Line.exe", "WeChat.exe", "Signal.exe"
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

    public static bool IsChatOrMessagingApp(string processName) =>
        !string.IsNullOrEmpty(processName) && ChatAndMessagingExes.Contains(processName);

    /// <summary>
    /// Chromium / Electron / WebView2 / Gecko / Chat apps build a lazy DOM accessibility tree on their main renderer
    /// thread AND allow UIA TextPatternRange.MoveEndpointByUnit to walk backwards out of an empty contenteditable chat
    /// composer into the contact/conversation header above it (causing contact names to jump into Zalo/Messenger inputs
    /// and stalling the first keystrokes after clicking a chat or switching tabs). Skip cross-process UIA caret probing
    /// on these windows (in-memory _wordHistory still provides 0ms Backspace word recall while typing).
    /// </summary>
    public static bool ShouldSkipCrossProcessUiaCaretProbe(string? processName, string? windowClass)
    {
        if (!string.IsNullOrEmpty(windowClass) &&
            (windowClass.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
             windowClass.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (string.IsNullOrEmpty(processName)) return false;

        return BrowserExes.Contains(processName) ||
               ElectronExes.Contains(processName) ||
               ChatAndMessagingExes.Contains(processName) ||
               processName.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ||
               processName.Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsLikelyBrowserNewTabTitle(string? windowTitle)
    {
        if (string.IsNullOrWhiteSpace(windowTitle)) return true;
        return windowTitle.StartsWith("New Tab", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("Thẻ mới", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("Tab mới", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("Trang mới", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("Start Page", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("Speed Dial", StringComparison.OrdinalIgnoreCase) ||
               windowTitle.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsMetroApp(string processName, string windowClass)
    {
        if (MetroUwpExes.Contains(processName)) return true;
        return windowClass.Equals("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase) ||
               windowClass.Equals("Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase);
    }

    public static bool MatchesProcessCsv(string processName, string? csvList)
    {
        if (string.IsNullOrWhiteSpace(processName) || string.IsNullOrWhiteSpace(csvList)) return false;
        string pNoExt = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName.Substring(0, processName.Length - 4)
            : processName;

        ReadOnlySpan<char> span = csvList.AsSpan();
        while (!span.IsEmpty)
        {
            int sep = span.IndexOfAny(',', ';');
            ReadOnlySpan<char> tok = (sep < 0 ? span : span.Slice(0, sep)).Trim();
            if (!tok.IsEmpty)
            {
                if (tok.Equals(processName, StringComparison.OrdinalIgnoreCase) ||
                    tok.Equals(pNoExt, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            if (sep < 0) break;
            span = span.Slice(sep + 1);
        }
        return false;
    }

    public static bool IsNonGameProductivityOrRemoteApp(string processName, string windowClass, AppSettings settings)
    {
        if (string.IsNullOrEmpty(processName)) return false;
        if (KnownGameExes.Contains(processName)) return false;

        if (BrowserExes.Contains(processName) ||
            ElectronExes.Contains(processName) ||
            MetroUwpExes.Contains(processName) ||
            ChatAndMessagingExes.Contains(processName) ||
            ProductivityNonGameExes.Contains(processName) ||
            LegacyComplexExes.Contains(processName) ||
            IsMetroApp(processName, windowClass) ||
            CadFontEngine.IsOfficeProcess(processName) ||
            CadFontEngine.IsAutoCad(processName) ||
            CadFontEngine.IsMicroStation(processName) ||
            MatchesProcessCsv(processName, settings.RemoteAppProcesses))
        {
            return true;
        }

        // Any Chromium / WebView2 / Electron / Firefox window class is a browser or desktop app (never a fullscreen game, even in YouTube F11!)
        if (!string.IsNullOrEmpty(windowClass) &&
            (windowClass.StartsWith("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
             windowClass.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return windowClass.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
               windowClass.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
               windowClass.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGame(string processName)
    {
        if (string.IsNullOrEmpty(processName)) return false;
        return KnownGameExes.Contains(processName);
    }

    public static bool IsBrowserWindow(string processName, string windowClass)
    {
        // Known process name → trust the browser list only (Spotify, Postman, Teams, CEF/WebView2 apps also use
        // Chrome_WidgetWin windows but must keep their own strategy). Class fallback only for Chrome cold start.
        if (!string.IsNullOrEmpty(processName))
            return BrowserExes.Contains(processName);
        return !string.IsNullOrEmpty(windowClass) &&
               (windowClass.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
                windowClass.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase));
    }

    public static InjectionStrategy ResolveStrategy(string processName, string windowTitle, string windowClass, AppSettings settings)
    {
        string safeTitle = windowTitle ?? string.Empty;
        string safeClass = windowClass ?? string.Empty;
        bool isBrowserWin = IsBrowserWindow(processName, safeClass);

        if (settings.FixExcelAndSheets)
        {
            if (!string.IsNullOrEmpty(processName) && processName.Equals("EXCEL.EXE", StringComparison.OrdinalIgnoreCase))
                return InjectionStrategy.SpreadsheetCellSafe;

            if (safeClass.StartsWith("XLMAIN", StringComparison.OrdinalIgnoreCase) ||
                safeClass.StartsWith("EXCEL", StringComparison.OrdinalIgnoreCase))
                return InjectionStrategy.SpreadsheetCellSafe;

            if (isBrowserWin &&
                (safeTitle.Contains("Google Sheets", StringComparison.OrdinalIgnoreCase) ||
                 safeTitle.Contains("Google Trang tính", StringComparison.OrdinalIgnoreCase) ||
                 safeTitle.Contains("Excel", StringComparison.OrdinalIgnoreCase) ||
                 safeTitle.Contains(".xlsx", StringComparison.OrdinalIgnoreCase)))
            {
                return InjectionStrategy.SpreadsheetCellSafe;
            }
        }

        if (settings.FixBrowserAutocomplete && isBrowserWin)
            return InjectionStrategy.BrowserAddressBarSafe;

        if (!string.IsNullOrEmpty(processName))
        {
            if (settings.FixVsCodeAndElectron && ElectronExes.Contains(processName))
                return InjectionStrategy.ElectronVsCodeSafe;

            if (IsMetroApp(processName, safeClass))
                return InjectionStrategy.MetroUwpSafe;

            if (settings.UseClipboardFallbackForComplexApps || LegacyComplexExes.Contains(processName))
                return InjectionStrategy.ClipboardAtomic;

            if (settings.GameModeEnabled && IsGame(processName))
                return InjectionStrategy.GameModeSafe;
        }
        else if (IsMetroApp(string.Empty, safeClass))
        {
            return InjectionStrategy.MetroUwpSafe;
        }

        return InjectionStrategy.FastDiffUnicode;
    }
}
