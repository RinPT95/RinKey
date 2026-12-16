using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;
using RinKey.Core;
using RinKey.Interop;
using RinKey.Services;

namespace RinKey.UI;

public partial class CadFontPromptWindow : Window
{
    private CadDrawingScanResult _scanResult;
    private readonly Action<CadDrawingScanResult>? _onInstalledCallback;
    private bool _isBusy;

    public CadFontPromptWindow(CadDrawingScanResult scanResult, bool isDarkTheme, Action<CadDrawingScanResult>? onInstalledCallback = null)
    {
        InitializeComponent();
        _scanResult = scanResult;
        _onInstalledCallback = onInstalledCallback;

        SourceInitialized += (_, _) =>
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.ApplyDarkTitleBar(hwnd, isDarkTheme);
        };
        Loaded += (_, _) => WindowZoomAnimator.ZoomIn(RootPromptBorder);
        Closing += (_, args) =>
        {
            if (_isBusy) args.Cancel = true;
        };

        BindScanResult(scanResult);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    public void BindScanResult(CadDrawingScanResult scanResult)
    {
        if (_isBusy) return;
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
        var activeScan = _scanResult;
        bool fullPack = ChkInstallFullPack.IsChecked == true;
        bool copyToDwg = ChkCopyShxBesideDwg.IsChecked == true;
        string? drawDir = !string.IsNullOrWhiteSpace(activeScan.DrawingPath)
            ? Path.GetDirectoryName(activeScan.DrawingPath)
            : null;

        SetBusy(true, "⏳ Đang kết nối kho Font CAD Tiếng Việt và kiểm tra chữ ký SHA-256...");
        CadFontInstallReport? report = null;
        try
        {
            var progress = new Progress<string>(msg =>
            {
                if (!IsLoaded) return;
                TxtProgressStatus.Text = "⏳ " + msg;
                TxtProgressStatus.Visibility = Visibility.Visible;
            });

            report = await CadFontPackService.DownloadAndInstallCadFontsAsync(
                activeScan.MissingFonts,
                installFullPack: fullPack,
                drawingDir: drawDir,
                runningCadExePath: activeScan.RunningCadExePath,
                copyShxToDrawingDir: copyToDwg,
                progress: progress);
        }
        catch (Exception ex)
        {
            App.LogError("CadFontPromptWindow.BtnAutoDownloadInstall_Click", ex);
            report = new CadFontInstallReport
            {
                Success = false,
                SummaryMessage = $"Lỗi cài đặt Font CAD: {ex.Message}"
            };
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
            else _isBusy = false;
        }

        _onInstalledCallback?.Invoke(activeScan);
        if (!IsLoaded || report == null) return;

        MessageBox.Show(
            this,
            report.SummaryMessage,
            report.Success ? "RinKey — Đã cài đặt Font CAD thành công" : "RinKey — Thông báo cài đặt Font CAD",
            MessageBoxButton.OK,
            report.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

        if (report.Success && IsLoaded)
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

        var activeScan = _scanResult;
        string selected = dlg.FileName;
        string sourceToScan = Path.GetExtension(selected).Equals(".zip", StringComparison.OrdinalIgnoreCase)
            ? selected
            : (Path.GetDirectoryName(selected) ?? selected);

        bool installAll = ChkInstallFullPack.IsChecked == true;
        string? drawDir = !string.IsNullOrWhiteSpace(activeScan.DrawingPath)
            ? Path.GetDirectoryName(activeScan.DrawingPath)
            : null;
        var targetDirs = CadFontPackService.DiscoverWritableCadSupportDirectories(activeScan.RunningCadExePath);
        if (ChkCopyShxBesideDwg.IsChecked == true && !string.IsNullOrWhiteSpace(drawDir) && Directory.Exists(drawDir))
            targetDirs.Add(drawDir);

        SetBusy(true, "⏳ Đang cài đặt Font vào Windows & thư mục Support CAD...");
        CadFontInstallReport? report = null;
        try
        {
            report = CadFontPackService.InstallCadFontsFromArchiveOrFolder(
                sourceToScan, activeScan.MissingFonts, installAllInSource: installAll, targetShxDirs: targetDirs);
        }
        catch (Exception ex)
        {
            App.LogError("CadFontPromptWindow.BtnInstallLocalZip_Click", ex);
            report = new CadFontInstallReport
            {
                Success = false,
                SummaryMessage = $"Lỗi cài đặt Font CAD từ tệp cục bộ: {ex.Message}"
            };
        }
        finally
        {
            if (IsLoaded) SetBusy(false);
            else _isBusy = false;
        }

        _onInstalledCallback?.Invoke(activeScan);
        if (!IsLoaded || report == null) return;
        MessageBox.Show(
            this,
            report.SummaryMessage,
            report.Success ? "RinKey — Đã cài đặt Font CAD thành công" : "RinKey — Thông báo",
            MessageBoxButton.OK,
            report.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

        if (report.Success && IsLoaded)
            Close();
    }

    private void BtnDismiss_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy) Close();
    }
}
