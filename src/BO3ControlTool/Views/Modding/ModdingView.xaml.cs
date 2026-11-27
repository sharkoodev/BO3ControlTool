using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using BO3ControlTool.Services;

namespace BO3ControlTool.Views.Modding;

public partial class ModdingView : UserControl
{
    private readonly ModScannerService _scanner = new();
    private readonly GscAnalyzerService _gscAnalyzer = new();

    private readonly ObservableCollection<ModFileInfo> _results = new();

    private CancellationTokenSource? _scanCts;

    private string? _gscPath;
    private string? _gscContent;
    private GscAnalysisResult? _gscResult;

    public ModdingView()
    {
        InitializeComponent();
        ResultsDataGrid.ItemsSource = _results;
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select your BO3 mods directory",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            FolderPathTextBox.Text = dialog.FolderName;
        }
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_scanCts != null)
            return;

        string path = FolderPathTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show(
                "Please select a directory first.",
                "Missing directory",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }

        if (!Directory.Exists(path))
        {
            MessageBox.Show(
                "The selected directory does not exist.",
                "Invalid directory",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }

        _scanCts = new CancellationTokenSource();
        CancellationToken token = _scanCts.Token;

        ScanButton.IsEnabled = false;
        ScanButton.Content = "SCANNING...";

        CancelScanButton.Visibility = Visibility.Visible;
        CancelScanButton.IsEnabled = true;

        ScanProgressBar.Visibility = Visibility.Visible;
        ScanProgressBar.IsIndeterminate = true;

        ScanStatusText.Text = "Scanning";
        ProgressText.Text = "Preparing scan...";
        ResultMessageText.Text = "Analysis in progress...";

        _results.Clear();
        FileCountText.Text = "0";

        try
        {
            var progress = new Progress<ModScanProgress>(update =>
            {
                if (update.File != null)
                {
                    _results.Add(update.File);
                    FileCountText.Text = _results.Count.ToString();
                }

                ProgressText.Text =
                    $"Files scanned: {update.FilesScanned:N0} | Current folder: {update.CurrentDirectory}";
            });

            var files = await Task.Run(
                () => _scanner.ScanDirectory(path, progress, token),
                token
            );

            ScanStatusText.Text = "Complete";

            ResultMessageText.Text = files.Count == 0
                ? "No files found in this directory."
                : $"Scan completed. {files.Count:N0} file(s) detected.";

            ProgressText.Text = $"Completed: {files.Count:N0} files scanned.";
        }
        catch (OperationCanceledException)
        {
            ScanStatusText.Text = "Cancelled";

            ResultMessageText.Text =
                $"Scan cancelled. {_results.Count:N0} file(s) detected before cancellation.";

            ProgressText.Text = "Scan cancelled by user.";
        }
        catch (Exception ex)
        {
            ScanStatusText.Text = "Error";
            ResultMessageText.Text = ex.Message;
            ProgressText.Text = "An error occurred.";

            MessageBox.Show(
                ex.Message,
                "Scan error",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
        finally
        {
            _scanCts?.Dispose();
            _scanCts = null;

            ScanButton.IsEnabled = true;
            ScanButton.Content = "START SCAN";

            CancelScanButton.Visibility = Visibility.Collapsed;
            CancelScanButton.IsEnabled = true;

            ScanProgressBar.IsIndeterminate = false;
            ScanProgressBar.Visibility = Visibility.Collapsed;
        }
    }

    private void CancelScanButton_Click(object sender, RoutedEventArgs e)
    {
        if (_scanCts == null)
            return;

        CancelScanButton.IsEnabled = false;
        ScanStatusText.Text = "Stopping...";

        _scanCts.Cancel();
    }

    // ======================================
    // GSC ANALYZER
    // ======================================

    private void OpenGscButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open a GSC source file",
            Filter = "GSC source files (*.gsc)|*.gsc|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            string content = _gscAnalyzer.ReadFile(dialog.FileName);

            _gscPath = dialog.FileName;
            _gscContent = content;
            _gscResult = null;

            GscFileNameText.Text = dialog.FileName;
            GscCodeTextBox.Text = FormatCodeWithLineNumbers(content);

            AnalyzeGscButton.IsEnabled = true;
            ExportGscButton.IsEnabled = false;

            GscFunctionsList.ItemsSource = null;
            GscEventsList.ItemsSource = null;
            GscDiagnosticsList.ItemsSource = null;

            GscLinesText.Text = "0";
            GscFunctionsCountText.Text = "0";
            GscEventsCountText.Text = "0";

            GscStatusText.Text = "Source loaded. Click ANALYZE to inspect it.";

        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "GSC open error",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private void AnalyzeGscButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gscPath) || _gscContent == null)
            return;

        try
        {
            _gscResult = _gscAnalyzer.Analyze(_gscPath, _gscContent);

            GscLinesText.Text = _gscResult.TotalLines.ToString();
            GscFunctionsCountText.Text = _gscResult.Functions.Count.ToString();
            GscEventsCountText.Text = _gscResult.Events.Count.ToString();

            GscFunctionsList.ItemsSource = _gscResult.Functions
                .Select(f => $"{f.Name}  —  Line {f.Line}")
                .ToList();

            GscEventsList.ItemsSource = _gscResult.Events.ToList();

            GscDiagnosticsList.ItemsSource = _gscResult.Diagnostics
                .Select(d => $"[{d.Severity}] Line {d.Line}: {d.Message}")
                .ToList();

            ExportGscButton.IsEnabled = true;

            GscStatusText.Text =
                $"Analysis complete: {_gscResult.Functions.Count} function(s), " +
                $"{_gscResult.Events.Count} event(s), " +
                $"{_gscResult.Diagnostics.Count} diagnostic(s).";
        }
        catch (Exception ex)
        {
            GscStatusText.Text = "Analysis failed.";

            MessageBox.Show(
                ex.Message,
                "GSC analysis error",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private void ExportGscButton_Click(object sender, RoutedEventArgs e)
    {
        if (_gscResult == null)
            return;

        var dialog = new SaveFileDialog
        {
            Title = "Export GSC analysis report",
            Filter = "Text report (*.txt)|*.txt",
            FileName = Path.GetFileNameWithoutExtension(_gscResult.FileName)
                       + "_analysis.txt",
            DefaultExt = ".txt"
        };

        if (dialog.ShowDialog() != true)
            return;

        try
        {
            File.WriteAllText(
                dialog.FileName,
                BuildGscReport(_gscResult),
                new UTF8Encoding(true)
            );

            GscStatusText.Text = "Report exported successfully.";

            MessageBox.Show(
                "The analysis report has been exported.",
                "Export complete",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Export error",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private static string FormatCodeWithLineNumbers(string content)
    {
        string[] lines = content.Replace("\r\n", "\n").Split('\n');

        return string.Join(
            Environment.NewLine,
            lines.Select((line, index) => $"{index + 1,4} | {line}")
        );
    }

    private static string BuildGscReport(GscAnalysisResult result)
    {
        var report = new StringBuilder();

        report.AppendLine("BLACK OPS III - GSC ANALYSIS REPORT");
        report.AppendLine("===================================");
        report.AppendLine();

        report.AppendLine($"File: {result.FileName}");
        report.AppendLine($"Total lines: {result.TotalLines}");
        report.AppendLine($"Characters: {result.CharacterCount}");
        report.AppendLine($"Functions: {result.Functions.Count}");
        report.AppendLine($"Events: {result.Events.Count}");
        report.AppendLine($"Diagnostics: {result.Diagnostics.Count}");
        report.AppendLine();

        report.AppendLine("DETECTED FUNCTIONS");
        report.AppendLine("------------------");

        if (result.Functions.Count == 0)
            report.AppendLine("No functions detected.");

        foreach (var function in result.Functions)
        {
            report.AppendLine(
                $"{function.Name} - Line {function.Line}"
            );
        }

        report.AppendLine();
        report.AppendLine("DETECTED EVENTS");
        report.AppendLine("---------------");

        if (result.Events.Count == 0)
            report.AppendLine("No events detected.");

        foreach (string eventName in result.Events)
            report.AppendLine(eventName);

        report.AppendLine();
        report.AppendLine("DIAGNOSTICS");
        report.AppendLine("-----------");

        if (result.Diagnostics.Count == 0)
            report.AppendLine("No potential structural issues detected.");

        foreach (var diagnostic in result.Diagnostics)
        {
            report.AppendLine(
                $"[{diagnostic.Severity}] Line {diagnostic.Line}: {diagnostic.Message}"
            );
        }

        report.AppendLine();
        report.AppendLine(
            "Note: These are heuristic checks, not a complete GSC syntax validation."
        );

        report.AppendLine(
            "The analyzer does not execute or modify the source file."
        );

        return report.ToString();
    }
}
