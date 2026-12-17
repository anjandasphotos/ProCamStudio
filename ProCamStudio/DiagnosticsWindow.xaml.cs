using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace ProCamStudio;

public partial class DiagnosticsWindow : Window
{
    private readonly string _report;

    public DiagnosticsWindow(string report)
    {
        InitializeComponent();
        _report = report;
        ReportTextBox.Text = report;
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_report);
            CopyStatusText.Text = "Copied to clipboard!";
        }
        catch
        {
            CopyStatusText.Text = "Clipboard unavailable.";
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save Camera Diagnostic Report",
            Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            FileName = $"CameraReport_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };

        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllText(dlg.FileName, _report);
            CopyStatusText.Text = $"Saved to {Path.GetFileName(dlg.FileName)}";
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
