using SnapExtract.App.Services;
using SnapExtract.Application.Import;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;

namespace SnapExtract.App.Tests.ViewModels;

// Each run stays pending until the test completes, fails or cancels it, so no test depends on timing.
internal sealed class FakeOcrEngine : IOcrEngine
{
    public List<Run> Runs { get; } = [];

    public Run LastRun => Runs[^1];

    public OcrEngineInfo Info { get; init; } = new("Fake", "1", true, true, [OcrLanguage.Vietnamese, OcrLanguage.English]);

    public Task<OcrPageResult> RecognizeAsync(PageImage page, OcrRequest request, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var run = new Run(page, request, progress, cancellationToken);
        Runs.Add(run);
        return run.Completion.Task.WaitAsync(cancellationToken);
    }

    public void Dispose()
    {
    }

    internal sealed record Run(PageImage Page, OcrRequest Request, IProgress<double>? Progress, CancellationToken CancellationToken)
    {
        public TaskCompletionSource<OcrPageResult> Completion { get; } = new();
    }
}

internal sealed class FakeClipboard : IClipboardService
{
    public string? Text { get; private set; }

    public bool Blocked { get; set; }

    public bool TrySetText(string text)
    {
        if (Blocked)
        {
            return false;
        }

        Text = text;
        return true;
    }
}

internal sealed class FakeConfirmation : IConfirmationService
{
    public bool Answer { get; set; } = true;

    public int Asked { get; private set; }

    public bool Confirm(string title, string message)
    {
        Asked++;
        return Answer;
    }
}

internal sealed class FakeFilePicker : IFilePickerService
{
    public string? SavePath { get; set; }

    public string? SuggestedFileName { get; private set; }

    public string? PickImageFile(IReadOnlyList<string> extensions) => null;

    public string? PickTextSavePath(string suggestedFileName)
    {
        SuggestedFileName = suggestedFileName;
        return SavePath;
    }
}

internal sealed class FakeImportService : IDocumentImportService
{
    public Exception? Error { get; set; }

    public Func<PageImage> CreatePage { get; init; } = () => OcrSamples.Page();

    public PageImage? LastPage { get; private set; }

    public IReadOnlyList<string> SupportedImageExtensions => [".png"];

    public bool CanImport(string filePath) => true;

    public Task<ImportedDocument> ImportImageAsync(string filePath, CancellationToken cancellationToken)
    {
        if (Error is not null)
        {
            return Task.FromException<ImportedDocument>(Error);
        }

        LastPage = CreatePage();
        return Task.FromResult(new ImportedDocument(new FakePageSource(filePath, LastPage), LastPage));
    }

    private sealed class FakePageSource(string name, PageImage page) : IPageSource
    {
        public SourceDocument Document { get; } = new(Guid.NewGuid(), name, DocumentKind.Image, 1, null);

        public Task<PageImage> RenderPageAsync(int pageNumber, int dpi, CancellationToken cancellationToken) => Task.FromResult(page);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

internal static class OcrSamples
{
    public static PageImage Page() => new(1, 200, 100, 200, PagePixelFormat.Gray8, 96, new byte[200 * 100]);

    // Two paragraphs, the first with two lines: "Hello world\nTotal 42\n\nBye"; only "42" is below the 0.6 threshold.
    public static OcrPageResult TwoParagraphs() => Result(
        Word("Hello", 0.95f, 0, 0, 0),
        Word("world", 0.60f, 0, 0, 1),
        Word("Total", 0.90f, 0, 1, 0),
        Word("42", 0.30f, 0, 1, 1),
        Word("Bye", null, 1, 2, 0));

    public static OcrPageResult Result(params OcrWord[] words)
        => new(1, 200, 100, words, new OcrEngineInfo("Fake", "1", true, true, [OcrLanguage.English]), [OcrLanguage.English]);

    public static OcrWord Word(string text, float? confidence, int block, int line, int index)
        => new(text, new BoundingBox(10 + (index * 40), 10 + (line * 20), 30, 12), confidence is { } c ? new Confidence(c) : null, block, line, index);
}
