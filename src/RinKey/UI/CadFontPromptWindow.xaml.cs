using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Services;

namespace RinKey.UI;

public partial class CadFontPromptWindow : Window
{
    private CadDrawingScanResult _scanResult;
    private readonly Action? _onInstalledCallback;
    private bool _isBusy;

    public CadFontPromptWindow(CadDrawingScanResult scanResult, bool isDarkTheme, Action? onInstalledCallback = null)
    {
        InitializeComponent();
        _scanResult = scanResult;
        _onInstalledCallback = onInstalledCallback;

        SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyDarkTitleBar(hwnd, isDarkTheme);
        };

        BindScanResult(scanResult);
    }

    public void BindScanResult(CadDrawingScanResult scanResult)
    {
        _scanResult = scanResult;
        var missing = scanResult.MissingFonts;
        ListMissingFonts.ItemsSource = missing;

        string encLabel = scanResult.DominantEncoding.HasValue
            ? EncodingConverter.GetEncodingDisplayName(scanResult.DominantEncoding.Value)
            : "Tự động";
        TxtSyncedEncodingBadge.Text = $"Đồng bộ: {encLabel}";

        TxtDrawingSubtitle.Text =
            $"Bản vẽ [{scanResult.DrawingDisplayName}] ({scanResult.CadVersionTag}) đang thiếu {missing.Count} font Tiếng Việt trên máy. " +
            "RinKey đề xuất tự động tải và cài vào cả Windows Fonts lẫn thư mục Support của CAD:";

        bool hasDrawingDir = !string.IsNullOrWhiteSpace(scanResult.DrawingPath) &&
                             Directory.Exists(Path.GetDirectoryName(scanResult.DrawingPath));
        ChkCopyShxBesideDwg.IsEnabled = hasDrawingDir;
        ChkCopyShxBesideDwg.Visibility = hasDrawingDir ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetBusy(bool busy, string status = "")
    {
        _isBusy = busy;
        BtnAutoDownloadInstall.IsEnabled = !busy;
        BtnInstallLocalZip.IsEnabled = !busy;
        BtnDismiss.IsEnabled = !busy;
        ChkInstallFullPack.IsEnabled = !busy;
        ChkCopyShxBesideDwg.IsEnabled = !busy;

        if (!string.IsNullOrWhiteSpace(status))
        {
            TxtProgressStatus.Text = status;
            TxtProgressStatus.Visibility = Visibility.Visible;
        }
        else if (!busy)
        {
            TxtProgressStatus.Visibility = Visibility.Collapsed;
        }
    }

    private async void BtnAutoDownloadInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        bool fullPack = ChkInstallFullPack.IsChecked == true;
        bool copyToDwg = ChkCopyShxBesideDwg.IsChecked == true;
        string? drawDir = !string.IsNullOrWhiteSpace(_scanResult.DrawingPath)
            ? Path.GetDirectoryName(_scanResult.DrawingPath)
            : null;

        SetBusy(true, "⏳ Đang kết nối kho Font CAD Tiếng Việt và kiểm tra chữ ký SHA-256...");
        var progress = new Progress<string>(msg =>
        {
            TxtProgressStatus.Text = "⏳ " + msg;
            TxtProgressStatus.Visibility = Visibility.Visible;
        });

        var report = await CadFontPackService.DownloadAndInstallCadFontsAsync(
            _scanResult.MissingFonts,
            installFullPack: fullPack,
            drawingDir: drawDir,
            runningCadExePath: _scanResult.RunningCadExePath,
            copyShxToDrawingDir: copyToDwg,
            progress: progress);

        SetBusy(false);
        _onInstalledCallback?.Invoke();

        MessageBox.Show(
            this,
            report.SummaryMessage,
            report.Success ? "RinKey — Đã cài đặt Font CAD thành công" : "RinKey — Thông báo cài đặt Font CAD",
            MessageBoxButton.OK,
            report.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

        if (report.Success)
            Close();
    }

    private void BtnInstallLocalZip_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        var dlg = new OpenFileDialog
        {
            Title = "Chọn gói Font CAD (.zip) hoặc tệp Font (.shx, .ttf, .otf) — Mẹo: Chọn 1 font bất kỳ để quét cả thư mục chứa font đó",
            Filter = "Gói ZIP & Font CAD (*.zip;*.shx;*.ttf;*.otf;*.rsc)|*.zip;*.shx;*.ttf;*.otf;*.rsc|Tất cả tệp (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != true) return;

        string selected = dlg.FileName;
        string sourceToScan = Path.GetExtension(selected).Equals(".zip", StringComparison.OrdinalIgnoreCase)
            ? selected
            : (Path.GetDirectoryName(selected) ?? selected);

        bool installAll = ChkInstallFullPack.IsChecked == true;
        string? drawDir = !string.IsNullOrWhiteSpace(_scanResult.DrawingPath)
            ? Path.GetDirectoryName(_scanResult.DrawingPath)
            : null;
        var targetDirs = CadFontPackService.DiscoverWritableCadSupportDirectories(_scanResult.RunningCadExePath);
        if (ChkCopyShxBesideDwg.IsChecked == true && !string.IsNullOrWhiteSpace(drawDir) && Directory.Exists(drawDir))
            targetDirs.Add(drawDir);

        SetBusy(true, "⏳ Đang cài đặt Font vào Windows & thư mục Support CAD...");
        var report = CadFontPackService.InstallCadFontsFromArchiveOrFolder(
            sourceToScan, _scanResult.MissingFonts, installAllInSource: installAll, targetShxDirs: targetDirs);
        SetBusy(false);

        _onInstalledCallback?.Invoke();
        MessageBox.Show(
            this,
            report.SummaryMessage,
            report.Success ? "RinKey — Đã cài đặt Font CAD thành công" : "RinKey — Thông báo",
            MessageBoxButton.OK,
            report.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

        if (report.Success)
            Close();
    }

    private void BtnDismiss_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy) Close();
    }
}
