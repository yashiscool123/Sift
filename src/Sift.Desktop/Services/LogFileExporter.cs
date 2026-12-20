using System.IO;
using Sift.Core.Engine;
using Sift.Core.Logs;
using Sift.Desktop.ViewModels;

namespace Sift.Desktop.Services;

/// <summary>Saves the current session query logs to a CSV file chosen by the user.</summary>
public static class LogFileExporter
{
    public static string ExportWithDialog(IShell host, ShellState state)
    {
        var session = state.App.Queries;
        if (session.Count == 0) return "There are no logs to export.";
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export local logs",
            FileName = $"sift_logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            Filter = "CSV file (*.csv)|*.csv|All files (*.*)|*.*",
            DefaultExt = ".csv",
        };
        if (dialog.ShowDialog() != true) return "";
        try
        {
            var records = session.Snapshot(QueryFilter.All, 1000);
            LogExportService.WriteCsv(dialog.FileName, records, state.App.GeoIp.Lookup);
            return $"Exported {records.Count} log entries to {dialog.FileName}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Could not export logs: " + ex.Message;
        }
    }
}
