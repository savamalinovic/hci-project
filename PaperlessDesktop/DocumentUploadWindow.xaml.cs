using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using PaperlessDesktop.Services;
using PaperlessDesktop.ViewModels;

namespace PaperlessDesktop;

public partial class DocumentUploadWindow : Window
{
    private readonly DocumentUploadViewModel viewModel;

    internal DocumentUploadWindow(PaperlessClient client, Uri server, string token, DocumentsViewModel documents)
    {
        InitializeComponent();
        viewModel = new DocumentUploadViewModel(client, server, token, documents.Tags, documents.Correspondents,
            documents.DocumentTypes, documents.PendingUpload);
        DataContext = viewModel;
    }

    internal bool IsCompleted => viewModel.IsCompleted;
    internal PendingUpload? Pending => viewModel.Pending;

    private void PickFile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = LocalizationService.Text("ChooseDocumentTitle"),
            CheckFileExists = true,
            Filter = LocalizationService.Text("ChooseDocumentFilter")
        };
        if (picker.ShowDialog(this) == true)
        {
            viewModel.SelectFile(picker.FileName);
            TitleTextBox.Focus();
        }
    }

    private void CreatedPicker_Loaded(object sender, RoutedEventArgs e)
    {
        CreatedPicker.Language = XmlLanguage.GetLanguage(LocalizationService.Language == "en" ? "en-US" : "sr-Latn-RS");
        CreatedPicker.DisplayDateEnd = DateTime.Today;
        if (CreatedPicker.Template.FindName("PART_TextBox", CreatedPicker) is TextBox dateTextBox)
        {
            dateTextBox.IsReadOnly = true;
        }
    }

    private void CreatedPicker_CalendarOpened(object sender, RoutedEventArgs e) =>
        CreatedPicker.DisplayDateEnd = DateTime.Today;

    private void ClearDate_Click(object sender, RoutedEventArgs e)
    {
        viewModel.CreatedDate = null;
        CreatedPicker.Focus();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!viewModel.CanClose)
        {
            e.Cancel = true;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel.Dispose();
        base.OnClosed(e);
    }
}
