using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.UI;

public partial class RemoteShortcutWindow : Window
{
    private readonly AppSettings _settings;
    private string _resolvedText = string.Empty;

    public string TextToSend { get; private set; } = string.Empty;
    public bool UseClipboard { get; private set; } = true;

    public RemoteShortcutWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        ChkRemoteUseClip.IsChecked = settings.RemoteShortcutUseClipboard;
        SourceInitialized += (_, _) =>
        {
            try { NativeMethods.ApplyDarkTitleBar(new WindowInteropHelper(this).Handle, SystemService.IsWindowsAppDarkMode()); }
            catch { }
        };
        Loaded += (_, _) => { TxtRemoteTrigger.Focus(); TxtRemoteTrigger.SelectAll(); };
    }

    private void TxtRemoteTrigger_TextChanged(object sender, TextChangedEventArgs e)
    {
        string trig = TxtRemoteTrigger.Text.Trim();
        if (string.IsNullOrEmpty(trig))
        {
            _resolvedText = string.Empty;
            TxtRemotePreview.Text = "(Nhập từ viết tắt, ví dụ: vn, ko, dn...)";
            return;
        }
        bool prev = _settings.MacroEnabled;
        _settings.MacroEnabled = true;
        bool matched = MacroEngine.TryMatch(trig, _settings, out string rep);
        _settings.MacroEnabled = prev;

        if (matched) { _resolvedText = rep; TxtRemotePreview.Text = $"→ {rep}"; }
        else { _resolvedText = trig; TxtRemotePreview.Text = $"(Không có trong bảng gõ tắt — nhấn Enter để gửi nguyên văn: \"{trig}\")"; }
    }

    private void TxtRemoteTrigger_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; CommitAndClose(); }
        else if (e.Key == Key.Escape) { e.Handled = true; DialogResult = false; Close(); }
    }

    private void BtnRemoteSend_Click(object sender, RoutedEventArgs e) => CommitAndClose();
    private void BtnClose_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }

    private void CommitAndClose()
    {
        if (string.IsNullOrEmpty(_resolvedText)) { DialogResult = false; Close(); return; }
        TextToSend = _resolvedText;
        UseClipboard = ChkRemoteUseClip.IsChecked == true;
        _settings.RemoteShortcutUseClipboard = UseClipboard;
        DialogResult = true;
        Close();
    }
}
