using System;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using RinKey.Interop;

namespace RinKey.Services;

/// <summary>
/// Ultra-lightweight background word reader for Retroactive Accenting.
/// Strictly isolated to genuine editable controls (never reads non-editable DOM nodes, list items,
/// conversation headers, or sibling elements above an empty chat composer).
/// </summary>
public static class CaretWordReader
{
    public static string? ReadWordImmediatelyBeforeCaret(IntPtr expectedForegroundHwnd, bool allowUia = true)
    {
        if (expectedForegroundHwnd == IntPtr.Zero) return null;
        if (NativeMethods.GetForegroundWindow() != expectedForegroundHwnd) return null;

        // Skip Windows Shell, Taskbar, Desktop, and Chromium/Gecko windows immediately (0ms!)
        string rootCls = NativeMethods.GetWindowClass(expectedForegroundHwnd);
        if (rootCls.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Fast Path 1: Classic Win32 Edit / RichEdit (< 0.3ms, zero COM, strictly scoped to focused Edit HWND!)
        if (NativeMethods.TryReadWin32EditWordBeforeCaret(expectedForegroundHwnd, out string? win32Word))
        {
            return ExtractTrailingWord(win32Word);
        }

        if (!allowUia) return null;

        // Extra defense: never run UIA TextPattern against Chromium / WebView2 / Electron / Gecko child or root HWNDs
        if (rootCls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
            rootCls.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        IntPtr focusChildHwnd = NativeMethods.GetFocusedChildOrRootHwnd(expectedForegroundHwnd);
        if (focusChildHwnd != IntPtr.Zero && focusChildHwnd != expectedForegroundHwnd)
        {
            string focusCls = NativeMethods.GetWindowClass(focusChildHwnd);
            if (focusCls.Contains("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) ||
                focusCls.Contains("MozillaWindowClass", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        // Fast Path 2: Windows UI Automation TextPattern (strictly native editable controls: Word, Notepad Win11, WPF...)
        try
        {
            if (NativeMethods.GetForegroundWindow() != expectedForegroundHwnd) return null;
            NativeMethods.GetWindowThreadProcessId(expectedForegroundHwnd, out uint fgPid);

            var focused = AutomationElement.FocusedElement;
            if (focused == null) return null;

            var cur = focused.Current;
            string fwId = cur.FrameworkId ?? string.Empty;
            if (fwId.Equals("Chrome", StringComparison.OrdinalIgnoreCase) ||
                fwId.Equals("Gecko", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            int focusedPid = cur.ProcessId;
            if (fgPid != 0 && focusedPid != 0 && (uint)focusedPid != fgPid)
            {
                // Allow UWP child process hosted inside ApplicationFrameHost.exe ONLY if its root window is expectedForegroundHwnd
                int nativeH = cur.NativeWindowHandle;
                if (nativeH == 0 || NativeMethods.GetAncestor(new IntPtr(nativeH), NativeMethods.GA_ROOT) != expectedForegroundHwnd)
                    return null;
            }

            bool hasValuePat = false;
            bool isReadOnly = false;
            string? controlVal = null;
            if (focused.TryGetCurrentPattern(ValuePattern.Pattern, out object? vpObj) && vpObj is ValuePattern vp)
            {
                hasValuePat = true;
                isReadOnly = vp.Current.IsReadOnly;
                controlVal = vp.Current.Value;
            }

            if (!IsSafeEditableUiaTarget(cur.ControlType, cur.IsEnabled, cur.IsKeyboardFocusable, hasValuePat, isReadOnly, controlVal))
                return null;

            if (focused.TryGetCurrentPattern(TextPattern.Pattern, out object? patternObj) &&
                patternObj is TextPattern textPattern)
            {
                TextPatternRange[]? selection = textPattern.GetSelection();
                if (selection == null || selection.Length == 0) return null;

                TextPatternRange caretRange = selection[0].Clone();

                // Reject read-only Document / RichText panes that expose TextPattern without ValuePattern
                if (Equals(caretRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), true))
                    return null;

                string selectedText = caretRange.GetText(4);
                if (!string.IsNullOrEmpty(selectedText)) return null;

                // Ensure caret is NOT sitting at the absolute start of the document/input (offset 0 -> nothing before caret!)
                TextPatternRange? docRange = textPattern.DocumentRange;
                if (docRange != null &&
                    caretRange.CompareEndpoints(TextPatternRangeEndpoint.Start, docRange, TextPatternRangeEndpoint.Start) <= 0)
                {
                    return null;
                }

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

                // Prevent range walk-out: clamp to DocumentRange start AND verify enclosing element never escaped into a non-edit UI node
                if (docRange != null &&
                    beforeRange.CompareEndpoints(TextPatternRangeEndpoint.Start, docRange, TextPatternRangeEndpoint.Start) < 0)
                {
                    beforeRange.MoveEndpointByRange(TextPatternRangeEndpoint.Start, docRange, TextPatternRangeEndpoint.Start);
                }

                var enclosing = beforeRange.GetEnclosingElement();
                if (enclosing != null)
                {
                    var encType = enclosing.Current.ControlType;
                    if (encType != null && !IsAllowedEnclosingTextControlType(encType))
                        return null;
                }

                string beforeText = beforeRange.GetText(14);
                // Reject cross-line / paragraph jumps (if beforeText ends after a newline or has nothing on current line)
                if (string.IsNullOrEmpty(beforeText)) return null;
                int lastNl = beforeText.LastIndexOfAny(new[] { '\r', '\n' });
                if (lastNl >= 0) beforeText = beforeText.Substring(lastNl + 1);

                string? extracted = ExtractTrailingWord(beforeText);
                return ValidateExtractedWordAgainstControlValue(extracted, hasValuePat, controlVal);
            }
        }
        catch
        {
            // Fail silently on protected/transient UIA elements
        }

        return null;
    }

    public static bool IsSafeEditableUiaTarget(
        ControlType? controlType,
        bool isEnabled,
        bool isKeyboardFocusable,
        bool hasValuePattern,
        bool isReadOnly,
        string? currentValue)
    {
        if (!isEnabled || !isKeyboardFocusable || controlType == null)
            return false;

        // STRICT ALLOWLIST: Only genuine text input / rich document editors!
        // Rejects ListItem, Button, Hyperlink, Text, Pane, TabItem, TreeItem, Custom, Group, Header, MenuItem, etc.
        bool isEditOrDoc = controlType == ControlType.Edit || controlType == ControlType.Document;
        if (!isEditOrDoc)
            return false;

        if (hasValuePattern)
        {
            if (isReadOnly) return false;
            // Empty chat input box / empty textbox -> NEVER read anything!
            if (string.IsNullOrWhiteSpace(currentValue)) return false;
        }

        return true;
    }

    private static bool IsAllowedEnclosingTextControlType(ControlType controlType) =>
        controlType == ControlType.Edit ||
        controlType == ControlType.Document ||
        controlType == ControlType.Text;

    public static string? ValidateExtractedWordAgainstControlValue(string? extractedWord, bool hasValuePattern, string? controlValue)
    {
        if (string.IsNullOrEmpty(extractedWord)) return null;
        if (!hasValuePattern) return extractedWord;
        if (string.IsNullOrWhiteSpace(controlValue)) return null;
        return controlValue.Contains(extractedWord, StringComparison.Ordinal) ? extractedWord : null;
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
