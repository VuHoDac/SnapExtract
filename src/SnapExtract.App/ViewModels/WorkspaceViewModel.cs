using System.IO;
using System.Globalization;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SnapExtract.App.Imaging;
using SnapExtract.App.Services;
using SnapExtract.Application.Errors;
using SnapExtract.Application.Import;
using SnapExtract.Core.Documents;

namespace SnapExtract.App.ViewModels;

public sealed partial class WorkspaceViewModel : ObservableObject
{
    private const double MinZoom = 0.01;
    private const double MaxZoom = 8.0;
    private const double ZoomStep = 1.25;

    private readonly IDocumentImportService _importService;
    private readonly IFilePickerService _filePicker;

    private ImportedDocument? _current;
    private CancellationTokenSource? _importCts;
    private double _viewportWidth;
    private double _viewportHeight;

    public WorkspaceViewModel(IDocumentImportService importService, IFilePickerService filePicker, TextResultViewModel textResult)
    {
        ArgumentNullException.ThrowIfNull(importService);
        ArgumentNullException.ThrowIfNull(filePicker);
        ArgumentNullException.ThrowIfNull(textResult);
        _importService = importService;
        _filePicker = filePicker;
        TextResult = textResult;
    }

    public TextResultViewModel TextResult { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage), nameof(ShowEmptyState))]
    [NotifyCanExecuteChangedFor(nameof(ZoomInCommand), nameof(ZoomOutCommand), nameof(FitToWindowCommand), nameof(ActualSizeCommand))]
    private BitmapSource? _previewImage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private string? _documentInfo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPageNotice))]
    private string? _pageNotice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomText))]
    private double _zoom = 1.0;

    [ObservableProperty]
    private bool _isFitToWindow = true;

    public bool HasImage => PreviewImage is not null;

    public bool ShowEmptyState => PreviewImage is null && !IsLoading;

    public bool HasError => ErrorMessage is not null;

    public bool HasPageNotice => PageNotice is not null;

    public string ZoomText => Math.Round(Zoom * 100).ToString("0", CultureInfo.CurrentCulture) + "%";

    /// <summary>Returns true if the file type can be imported (used for drag-over feedback).</summary>
    public bool CanImport(string filePath) => _importService.CanImport(filePath);

    /// <summary>Imports the single file of a drop; several files are rejected with a message.</summary>
    public Task ImportDroppedFilesAsync(IReadOnlyList<string> filePaths)
    {
        if (filePaths.Count != 1)
        {
            ErrorMessage = "Drop one image file at a time.";
            return Task.CompletedTask;
        }

        return ImportFileAsync(filePaths[0]);
    }

    /// <summary>Imports an image and replaces the current preview; the previous image stays if the import fails.</summary>
    public async Task ImportFileAsync(string filePath)
    {
        // A newer import supersedes one still loading.
        _importCts?.Cancel();
        using var cts = new CancellationTokenSource();
        _importCts = cts;

        IsLoading = true;
        ErrorMessage = null;
        StatusMessage = $"Opening {Path.GetFileName(filePath)}…";
        try
        {
            var imported = await _importService.ImportImageAsync(filePath, cts.Token);
            BitmapSource preview;
            try
            {
                preview = await Task.Run(() => PreviewBitmapFactory.Create(imported.FirstPage), cts.Token);
            }
            catch
            {
                await imported.DisposeAsync();
                throw;
            }

            if (cts.IsCancellationRequested)
            {
                await imported.DisposeAsync();
                return;
            }

            var previous = _current;
            _current = imported;
            Show(imported, preview);
            if (previous is not null)
            {
                await previous.DisposeAsync();
            }
        }
        catch (Exception ex)
        {
            // Never rethrow: callers are a command and an async void drop handler. A superseded import stays silent.
            if (!cts.IsCancellationRequested)
            {
                ShowError(ex is DocumentImportException importError
                    ? importError.Message
                    : "The image could not be opened because of an unexpected error.");
            }
        }
        finally
        {
            if (ReferenceEquals(_importCts, cts))
            {
                _importCts = null;
                IsLoading = false;
            }
        }
    }

    /// <summary>Called by the view when the preview area is resized; keeps fit-to-window current.</summary>
    public void UpdateViewport(double width, double height)
    {
        _viewportWidth = width;
        _viewportHeight = height;
        if (IsFitToWindow)
        {
            ApplyFit();
        }
    }

    // Concurrent executions allowed so Open stays enabled while a slow file loads; the newer import supersedes the older.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenImageAsync()
    {
        var filePath = _filePicker.PickImageFile(_importService.SupportedImageExtensions);
        if (filePath is not null)
        {
            await ImportFileAsync(filePath);
        }
    }

    [RelayCommand]
    private void DismissError() => ErrorMessage = null;

    [RelayCommand(CanExecute = nameof(HasImage))]
    private void ZoomIn() => SetZoom(Zoom * ZoomStep);

    [RelayCommand(CanExecute = nameof(HasImage))]
    private void ZoomOut() => SetZoom(Zoom / ZoomStep);

    [RelayCommand(CanExecute = nameof(HasImage))]
    private void ActualSize() => SetZoom(1.0);

    [RelayCommand(CanExecute = nameof(HasImage))]
    private void FitToWindow()
    {
        IsFitToWindow = true;
        ApplyFit();
    }

    private void SetZoom(double zoom)
    {
        IsFitToWindow = false;
        Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
    }

    // Shrink-only fit: small images stay at 100% instead of being blown up.
    private void ApplyFit()
    {
        if (PreviewImage is not { } image || _viewportWidth <= 0 || _viewportHeight <= 0)
        {
            return;
        }

        var fit = Math.Min(_viewportWidth / image.PixelWidth, _viewportHeight / image.PixelHeight);
        Zoom = Math.Clamp(Math.Min(fit, 1.0), MinZoom, MaxZoom);
    }

    private void Show(ImportedDocument imported, BitmapSource preview)
    {
        var page = imported.FirstPage;
        var document = imported.Document;

        PreviewImage = preview;
        TextResult.SetPage(page, document.DisplayName);
        DocumentInfo = string.Format(
            CultureInfo.CurrentCulture,
            "{0}  ·  {1:N0} × {2:N0} px  ·  {3} DPI  ·  {4}",
            document.DisplayName,
            page.Width,
            page.Height,
            page.Dpi,
            page.Format == PagePixelFormat.Gray8 ? "Grayscale" : "Color");
        PageNotice = document.PageCount > 1
            ? $"This file contains {document.PageCount} pages. Only page 1 is shown; viewing other pages is not supported yet."
            : null;
        StatusMessage = $"Opened {document.DisplayName}";

        IsFitToWindow = true;
        ApplyFit();
    }

    private void ShowError(string message)
    {
        ErrorMessage = message;
        StatusMessage = PreviewImage is null ? "Ready" : "The previous image is still shown.";
    }
}
