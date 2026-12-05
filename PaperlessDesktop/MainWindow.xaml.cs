using System.IO;
using System.Net;
using Microsoft.Win32;
using System.Net.Http;
using System.Windows;
using System.Windows.Data;
using System.Windows.Controls;
using PaperlessDesktop.Services;
using PaperlessDesktop.ViewModels;

namespace PaperlessDesktop;

public partial class MainWindow : Window
{
    private readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HttpClient uploadHttpClient = new() { Timeout = TimeSpan.FromMinutes(2) };
    private readonly HttpClient geminiHttpClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(18),
    };
    private readonly CancellationTokenSource downloadLifetime = new();
    private readonly PaperlessClient client;
    private readonly DocumentsViewModel viewModel;

    public MainWindow()
    {
        InitializeComponent();
        ThemeService.TrackWindow(this);
        client = new PaperlessClient(httpClient);
        viewModel = new DocumentsViewModel(client);
        DataContext = viewModel;
        ServerAddress.Text = Environment.GetEnvironmentVariable("PAPERLESS_SERVER_URL") ?? string.Empty;
    }

    private async void LoadDocuments_Click(object sender, RoutedEventArgs e)
    {
        var invalidField = await viewModel.ConnectAsync(ServerAddress.Text, ApiToken.Password);
        switch (invalidField)
        {
            case InvalidConnectionField.Address:
                ServerAddress.Focus();
                break;
            case InvalidConnectionField.Token:
                ApiToken.Focus();
                break;
        }
    }

    private void ClosePreview_Click(object sender, RoutedEventArgs e)
    {
        viewModel.SelectedDocument = null;
        DocumentViews.Focus();
    }

    private async void DownloadDocument_Click(object sender, RoutedEventArgs e)
    {
        if (viewModel.SelectedDocument is not { } document || viewModel.GetActiveConnection() is not { } connection)
        {
            return;
        }

        DownloadDocumentButton.IsEnabled = false;
        var cancellationToken = downloadLifetime.Token;
        try
        {
            var id = document.Document.Id;
            using var response = await client.OpenDocumentDownloadAsync(connection.Server, connection.Token, id, cancellationToken);
            var disposition = response.Content.Headers.ContentDisposition;
            var fileName = Path.GetFileName((disposition?.FileNameStar ?? disposition?.FileName)?.Trim('"'));
            var dialog = new SaveFileDialog
            {
                Title = LocalizationService.Text("PreviewDownloadButton"),
                Filter = LocalizationService.Text("PreviewDownloadFilter"),
                FileName = string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                    ? $"document-{id}"
                    : fileName,
            };
            if (dialog.ShowDialog(this) == true)
            {
                using var transfer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                transfer.CancelAfter(TimeSpan.FromMinutes(2));
                await PaperlessClient.SaveDocumentDownloadAsync(response.Content, dialog.FileName, transfer.Token);
            }
        }
        catch (Exception error) when (error is HttpRequestException or IOException or UnauthorizedAccessException
            or InvalidDataException or OperationCanceledException)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                var message = error switch
                {
                    HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden } => "PreviewAccessDenied",
                    OperationCanceledException => "PreviewDownloadTimeout",
                    _ => "PreviewSaveDownloadFailed",
                };
                MessageBox.Show(this, LocalizationService.Text(message),
                    LocalizationService.Text("PreviewDownloadButton"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            DownloadDocumentButton.IsEnabled = true;
        }
    }

    private void PreviewImage_TargetUpdated(object sender, DataTransferEventArgs e)
    {
        PreviewScroll.ScrollToHome();
        UpdatePreviewWidth();
    }

    private void PreviewScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportWidthChange != 0)
        {
            UpdatePreviewWidth();
        }
    }

    private void PreviewZoom_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdatePreviewWidth();

    private void PreviewFitWidth_Click(object sender, RoutedEventArgs e)
    {
        PreviewZoom.Value = 1;
        PreviewScroll.ScrollToLeftEnd();
    }

    private void UpdatePreviewWidth()
    {
        if (PreviewScroll?.ViewportWidth is > 0 and < double.PositiveInfinity && PreviewZoom is not null)
        {
            PreviewImage.Width = PreviewScroll.ViewportWidth * PreviewZoom.Value;
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app)
        {
            var settings = new SettingsWindow(app) { Owner = this };
            ThemeService.TrackWindow(settings);
            settings.ShowDialog();
        }
    }

    private async void NaturalSearch_Click(object sender, RoutedEventArgs e)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        var model = Environment.GetEnvironmentVariable("GEMINI_MODEL");
        var gemini = string.IsNullOrWhiteSpace(apiKey) ? null : new GeminiSearchInterpreter(geminiHttpClient,
            apiKey.Trim(), string.IsNullOrWhiteSpace(model) ? "gemini-3.5-flash-lite" : model.Trim());
        var search = new NaturalSearchWindow(viewModel, gemini) { Owner = this };
        ThemeService.TrackWindow(search);
        if (search.ShowDialog() == true && search.Criteria is { } criteria)
        {
            await viewModel.ApplyNaturalSearchAsync(criteria);
        }
    }

    private async void UploadDocument_Click(object sender, RoutedEventArgs e)
    {
        if (viewModel.GetActiveConnection() is { } connection)
        {
            var upload = new DocumentUploadWindow(new PaperlessClient(uploadHttpClient), connection.Server,
                connection.Token, viewModel) { Owner = this };
            ThemeService.TrackWindow(upload);
            upload.ShowDialog();
            await viewModel.FinishUploadAsync(upload.Pending, upload.IsCompleted);
        }
    }

    private async void ManageTags_Click(object sender, RoutedEventArgs e)
    {
        if (viewModel.GetActiveConnection() is { } connection)
        {
            var manager = new TagManagerWindow(client, connection.Server, connection.Token) { Owner = this };
            ThemeService.TrackWindow(manager);
            manager.ShowDialog();
            if (manager.TagsChanged)
            {
                await viewModel.RefreshAfterTagChangesAsync();
            }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        downloadLifetime.Cancel();
        downloadLifetime.Dispose();
        viewModel.Dispose();
        geminiHttpClient.Dispose();
        uploadHttpClient.Dispose();
        httpClient.Dispose();
        base.OnClosed(e);
    }
}
