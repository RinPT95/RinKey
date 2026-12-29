using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Models;
using RinKey.Services;

namespace RinKey.UI;

public partial class PhraseDictionaryWindow : Window
{
    private List<PhraseRuleEntry> _allRules = new();

    public PhraseDictionaryWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                bool dark = Application.Current is App a
                    ? SystemService.ResolveShouldUseDarkTheme(a.Settings.ThemeMode)
                    : SystemService.IsWindowsAppDarkMode();
                NativeMethods.ApplyDarkTitleBar(hwnd, dark);
                HwndSource.FromHwnd(hwnd)?.AddHook(WndProcHook);
            }
            catch { }
        };
        Loaded += (_, _) => WindowZoomAnimator.ZoomIn(RootDictBorder);
        RefreshGrid();
    }

    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_GETMINMAXINFO)
        {
            try
            {
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
                int minW = (int)Math.Ceiling(MinWidth * dpi.DpiScaleX);
                int minH = (int)Math.Ceiling(MinHeight * dpi.DpiScaleY);
                if (NativeMethods.ApplyMonitorWorkAreaMaxInfo(hwnd, lParam, minW, minH))
                    handled = true;
            }
            catch { }
        }
        return IntPtr.Zero;
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (RootDictBorder != null)
        {
            bool isMax = WindowState == WindowState.Maximized;
            RootDictBorder.CornerRadius = isMax ? new CornerRadius(0) : new CornerRadius(28);
            RootDictBorder.BorderThickness = isMax ? new Thickness(0) : new Thickness(1.35);
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void RefreshGrid()
    {
        PhraseDictionaryEngine.EnsureLoaded();
        _allRules = PhraseDictionaryEngine.GetRulesSnapshot();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string q = (TxtSearch.Text ?? string.Empty).Trim();
        var filtered = string.IsNullOrEmpty(q)
            ? _allRules
            : _allRules.Where(r => r.Wrong.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                   r.Right.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        GridPhrases.ItemsSource = null;
        GridPhrases.ItemsSource = filtered;
        TxtRuleStatus.Text = $"Tổng cộng: {_allRules.Count} quy tắc cụm từ (đang hiển thị {filtered.Count}) · Tệp: {Path.GetFileName(PhraseDictionaryEngine.GetDictionaryFilePath())}";
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void GridPhrases_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridPhrases.SelectedItem is PhraseRuleEntry item)
        {
            TxtWrong.Text = item.Wrong;
            TxtRight.Text = item.Right;
        }
    }

    private void TxtInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; SaveCurrentInput(); }
    }

    private void BtnSaveRule_Click(object sender, RoutedEventArgs e) => SaveCurrentInput();

    private void SaveCurrentInput()
    {
        string w = (TxtWrong.Text ?? string.Empty).Trim();
        string r = (TxtRight.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(w) || string.IsNullOrWhiteSpace(r))
        {
            MessageBox.Show("Vui lòng nhập cả cụm từ viết sai (2–4 từ) và cụm từ chuẩn thay thế.", "Từ điển cụm từ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        PhraseDictionaryEngine.AddOrUpdateRule(w, r, enabled: true);
        TxtWrong.Clear();
        TxtRight.Clear();
        RefreshGrid();
    }

    private void BtnDeleteRule_Click(object sender, RoutedEventArgs e)
    {
        string target = (GridPhrases.SelectedItem as PhraseRuleEntry)?.Wrong ?? (TxtWrong.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(target)) return;
        PhraseDictionaryEngine.RemoveRule(target);
        TxtWrong.Clear();
        TxtRight.Clear();
        RefreshGrid();
    }

    private void ChkRuleEnabled_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as CheckBox)?.DataContext is PhraseRuleEntry entry)
        {
            PhraseDictionaryEngine.AddOrUpdateRule(entry.Wrong, entry.Right, entry.Enabled);
        }
    }

    private void BtnOpenFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            PhraseDictionaryEngine.EnsureLoaded();
            string path = PhraseDictionaryEngine.GetDictionaryFilePath();
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không mở được tệp từ điển:\n{ex.Message}", "RinKey", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BtnReload_Click(object sender, RoutedEventArgs e)
    {
        PhraseDictionaryEngine.ReloadFromFile();
        RefreshGrid();
    }

    private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Khôi phục lại 201 mẫu cụm từ mặc định của RinKey?", "Xác nhận",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            PhraseDictionaryEngine.ResetToDefaults();
            RefreshGrid();
        }
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
