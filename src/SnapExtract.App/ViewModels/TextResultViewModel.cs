using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SnapExtract.App.Services;
using SnapExtract.Application.Export;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using SnapExtract.Core.Settings;

namespace SnapExtract.App.ViewModels;

// Runs OCR on the current page and holds the editable text; Result stays exactly as the engine returned it.
public sealed partial class TextResultViewModel : ObservableObject
{
    private readonly IOcrEngine _engine;
    private readonly AppSettings _settings;
    private readonly IClipboardService _clipboard;
    private readonly IConfirmationService _confirmation;
    private readonly IFilePickerService _filePicker;
    private readonly TextFileExporter _exporter;

    private PageImage? _page;
    private string _pageName = string.Empty;
    private string _resultSource = string.Empty;
    private string _originalText = string.Empty;

    // Identifies the active run; a run that no longer owns this field must not touch the UI state.
    private CancellationTokenSource? _runCts;

    public TextResultViewModel(
        IOcrEngine engine,
        AppSettings settings,
        IClipboardService clipboard,
        IConfirmationService confirmation,
        IFilePickerService filePicker,
        TextFileExporter exporter)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(confirmation);
        ArgumentNullException.ThrowIfNull(filePicker);
        ArgumentNullException.ThrowIfNull(exporter);
        _engine = engine;
        _settings = settings;
        _clipboard = clipboard;
        _confirmation = confirmation;
        _filePicker = filePicker;
        _exporter = exporter;

        // Default language first, then the other installed ones. The default is listed even without its model, so Run OCR can explain what is missing.
        Languages = engine.Info.AvailableLanguages
            .Prepend(settings.OcrLanguages[0])
            .Distinct()
            .Select(l => new LanguageOption(l, LanguageName(l)))
            .ToArray();
        _selectedLanguage = Languages[0];
    }

    public IReadOnlyList<LanguageOption> Languages { get; }

    // One language per run: languages are never combined automatically.
    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning), nameof(CanChangeLanguage), nameof(IsFailed), nameof(PlaceholderText))]
    [NotifyCanExecuteChangedFor(nameof(RunOcrCommand), nameof(CancelOcrCommand))]
    private TextResultState _state;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasText), nameof(ShowPlaceholder))]
    [NotifyCanExecuteChangedFor(nameof(CopyTextCommand), nameof(SaveTextCommand))]
    private OcrPageResult? _result;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyTextCommand), nameof(SaveTextCommand))]
    private string _editedText = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private string _actionFeedback = string.Empty;

    // Words of the current image to highlight; empty when the shown text belongs to an earlier image.
    [ObservableProperty]
    private IReadOnlyList<OcrWord> _lowConfidenceWords = [];

    public bool IsRunning => State == TextResultState.Running;

    public bool CanChangeLanguage => !IsRunning;

    public bool IsFailed => State == TextResultState.Failed;

    // Based on the OCR result, not the edited text, so the editor stays open when the user clears it.
    public bool HasText => Result is { Words.Count: > 0 };

    public bool ShowPlaceholder => !HasText;

    public bool IsEdited => HasText && !string.Equals(EditedText, _originalText, StringComparison.Ordinal);

    public string PlaceholderText => State switch
    {
        TextResultState.Running => "The recognized text will appear here.",
        TextResultState.NoText => "No text was recognized in this image.",
        _ when _page is null => "Open an image to recognize its text.",
        _ => "Choose Run OCR to recognize the text in this image.",
    };

    /// <summary>Switches to a newly imported page: stops a run on the old page and keeps any existing text until OCR replaces it.</summary>
    public void SetPage(PageImage page, string displayName)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(displayName);

        var superseded = _runCts;
        _runCts = null;
        superseded?.Cancel();

        _page = page;
        _pageName = displayName;
        LowConfidenceWords = [];
        if (!HasText)
        {
            Result = null;
        }

        State = HasText ? TextResultState.Success : TextResultState.Empty;
        Message = HasText ? $"This text is from {_resultSource}. Run OCR to replace it." : string.Empty;
        OnPropertyChanged(nameof(PlaceholderText));
        RunOcrCommand.NotifyCanExecuteChanged();
    }

    private bool CanRunOcr => _page is not null && !IsRunning;

    [RelayCommand(CanExecute = nameof(CanRunOcr))]
    private async Task RunOcrAsync()
    {
        if (!CanRunOcr)
        {
            return;
        }

        if (IsEdited && !_confirmation.Confirm("Replace edited text?", "Running OCR again will replace the text you have edited. Continue?"))
        {
            return;
        }

        // Read after the dialog: an import may have finished while it was open.
        if (_page is not { } page)
        {
            return;
        }

        var pageName = _pageName;
        using var cts = new CancellationTokenSource();
        _runCts = cts;
        ActionFeedback = string.Empty;
        Message = "Recognizing text…";
        State = TextResultState.Running;

        try
        {
            var result = await _engine.RecognizeAsync(page, new OcrRequest([SelectedLanguage.Language]), progress: null, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            ShowResult(result, pageName);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // Superseded by a new image: SetPage has already set the state.
            if (ReferenceEquals(_runCts, cts))
            {
                ShowUnchanged(TextResultState.Cancelled, "OCR was cancelled.");
            }
        }
        catch (Exception ex)
        {
            // Never rethrow: the caller is a command. OcrEngineException messages are written for users; others are not.
            if (ReferenceEquals(_runCts, cts))
            {
                ShowUnchanged(
                    TextResultState.Failed,
                    ex is OcrEngineException ? ex.Message : "The text could not be recognized because of an unexpected error.");
            }
        }
        finally
        {
            if (ReferenceEquals(_runCts, cts))
            {
                _runCts = null;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void CancelOcr() => _runCts?.Cancel();

    private bool HasTextToExport => HasText && !string.IsNullOrWhiteSpace(EditedText);

    [RelayCommand(CanExecute = nameof(HasTextToExport))]
    private void CopyText()
    {
        // OCR text uses LF and typed line breaks are CRLF; the clipboard gets one consistent Windows style.
        ActionFeedback = _clipboard.TrySetText(EditedText.ReplaceLineEndings("\r\n"))
            ? "Copied to clipboard."
            : "The clipboard is in use by another program. Try again.";
    }

    [RelayCommand(CanExecute = nameof(HasTextToExport))]
    private async Task SaveTextAsync()
    {
        var path = _filePicker.PickTextSavePath(Path.GetFileNameWithoutExtension(_resultSource) + ".txt");
        if (path is null)
        {
            return;
        }

        try
        {
            await _exporter.SaveAsync(path, EditedText, CancellationToken.None);
            ActionFeedback = $"Saved to {Path.GetFileName(path)}.";
        }
        catch (Exception)
        {
            // Never rethrow: the caller is a command. The cause may contain the full path, so it is not shown.
            ActionFeedback = $"{Path.GetFileName(path)} could not be saved. Check that the folder is writable and the file is not open elsewhere.";
        }
    }

    partial void OnEditedTextChanged(string value) => ActionFeedback = string.Empty;

    // The only place that replaces text: reached by a completed run, never by a failed or cancelled one.
    private void ShowResult(OcrPageResult result, string pageName)
    {
        _resultSource = pageName;
        _originalText = result.ToPlainText();
        Result = result;
        EditedText = _originalText;
        LowConfidenceWords = result.Words
            .Where(w => w.Confidence is { } c && c.Value < _settings.LowConfidenceThreshold && w.Bounds is { Width: > 0, Height: > 0 })
            .ToArray();
        Message = HasText ? DescribeResult(result) : string.Empty;
        State = HasText ? TextResultState.Success : TextResultState.NoText;
    }

    private void ShowUnchanged(TextResultState state, string message)
    {
        Message = HasText ? $"{message} The text from {_resultSource} is unchanged." : message;
        State = state;
    }

    private static string LanguageName(OcrLanguage language) => CultureInfo.GetCultureInfo(language.Code).EnglishName;

    private string DescribeResult(OcrPageResult result)
    {
        var languages = string.Join(" + ", result.Languages.Select(LanguageName));
        var summary = string.Format(CultureInfo.CurrentCulture, "{0}  ·  {1}  ·  Words: {2:N0}", _resultSource, languages, result.Words.Count);
        return LowConfidenceWords.Count == 0
            ? summary
            : string.Format(CultureInfo.CurrentCulture, "{0}  ·  Low confidence: {1:N0} (highlighted in the image)", summary, LowConfidenceWords.Count);
    }
}
