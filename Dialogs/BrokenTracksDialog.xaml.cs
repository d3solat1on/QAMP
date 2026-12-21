using System.Windows;

namespace QAMP.Dialogs;

public partial class BrokenTracksDialog : Window
{
    public BrokenTracksDialog(string summary, string report)
    {
        InitializeComponent();
        SummaryText.Text = summary;
        ReportText.Text = report;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
