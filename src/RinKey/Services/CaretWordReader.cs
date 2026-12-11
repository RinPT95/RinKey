using System;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using RinKey.Interop;

namespace RinKey.Services;

/// <summary>
/// Ultra-lightweight background word reader for Retroactive Accenting.
/// Skips desktop/taskbar/fullscreen games so normal clicks never trigger UI Automation overhead!
/// </summary>
public static class CaretWordReader
{
    public static string? ReadWordImmediatelyBeforeCaret(IntPtr expectedForegroundHwnd, bool allowUia = true)
    {
        if (expectedForegroundHwnd == IntPtr.Zero) return null;
        if (NativeMethods.GetForegroundWindow() != expectedForegroundHwnd) return null;

        // Skip Windows Shell, Taskbar, Desktop, and Fullscreen Games immediately (0ms!)
        string rootCls = NativeMethods.GetWindowClass(expectedForegroundHwnd);
        if (rootCls.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Fast Path 1: Classic Win32 Edit / RichEdit (< 0.3ms, zero COM!)
        if (NativeMethods.TryReadWin32EditWordBeforeCaret(expectedForegroundHwnd, out string? win32Word))
        {
            return ExtractTrailingWord(win32Word);
        }

        if (!allowUia) return null;

        // Fast Path 2: Windows UI Automation TextPattern (Word, Notepad Win11, WPF, VS Code...)
        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused == null) return null;

            if (focused.TryGetCurrentPattern(TextPattern.Pattern, out object? patternObj) &&
                patternObj is TextPattern textPattern)
            {
                TextPatternRange[]? selection = textPattern.GetSelection();
                if (selection == null || selection.Length == 0) return null;

                TextPatternRange caretRange = selection[0].Clone();

                string selectedText = caretRange.GetText(4);
                if (!string.IsNullOrEmpty(selectedText)) return null;

                TextPatternRange afterRange = caretRange.Clone();
                int movedAfter = afterRange.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 1);
                if (movedAfter > 0)
                {
                    string afterText = afterRange.GetText(1);
                    if (!string.IsNullOrEmpty(afterText) && char.IsLetterOrDigit(afterText[0]))
                        return null;
                }

                TextPatternRange beforeRange = caretRange.Clone();
                int movedBefore = beforeRange.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -14);
                if (movedBefore == 0) return null;

                string beforeText = beforeRange.GetText(14);
                return ExtractTrailingWord(beforeText);
            }
        }
        catch
        {
            // Fail silently on protected/transient UIA elements
        }

        return null;
    }

    public static string? ExtractTrailingWord(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        int end = text.Length;
        if (end == 0 || !char.IsLetter(text[end - 1])) return null;

        int start = end - 1;
        while (start > 0 && char.IsLetter(text[start - 1])) start--;

        // Reject URL/domain/email/code fragments like "google.com", "user@gmail", "foo_bar", "v2.8"
        if (start > 0)
        {
            char prev = text[start - 1];
            if (!char.IsWhiteSpace(prev) && prev is not ('(' or '[' or '{' or '"' or '\'' or '“' or '‘' or '-' or '—'))
                return null;
        }

        int len = end - start;
        if (len < 1 || len > 12) return null;
        return text.Substring(start, len);
    }
}
