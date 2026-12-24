using SnapExtract.App.ViewModels;
using SnapExtract.Application.Errors;
using SnapExtract.Application.Export;
using SnapExtract.Core.Settings;
using Xunit;

namespace SnapExtract.App.Tests.ViewModels;

// Import and OCR working together; decoding and recognition are faked.
public sealed class WorkspaceViewModelTests
{
    private readonly FakeOcrEngine _engine = new();
    private readonly FakeImportService _import = new();
    private readonly WorkspaceViewModel _workspace;

    public WorkspaceViewModelTests()
        => _workspace = new WorkspaceViewModel(
            _import,
            new FakeFilePicker(),
            new TextResultViewModel(_engine, new AppSettings(), new FakeClipboard(), new FakeConfirmation(), new FakeFilePicker(), new TextFileExporter()));

    [Fact]
    public async Task ImportedImage_IsThePageSentToOcr()
    {
        await _workspace.ImportFileAsync("scan.png");
        Assert.True(_workspace.HasImage);

        var run = _workspace.TextResult.RunOcrCommand.ExecuteAsync(null);
        Assert.Same(_import.LastPage, _engine.LastRun.Page);

        _engine.LastRun.Completion.SetResult(OcrSamples.TwoParagraphs());
        await run;
        Assert.Equal(TextResultState.Success, _workspace.TextResult.State);
    }

    [Fact]
    public async Task SuccessfulImportDuringOcr_CancelsTheRun()
    {
        await _workspace.ImportFileAsync("first.png");
        var run = _workspace.TextResult.RunOcrCommand.ExecuteAsync(null);

        await _workspace.ImportFileAsync("second.png");
        await run;

        Assert.True(_engine.LastRun.CancellationToken.IsCancellationRequested);
        Assert.Equal(TextResultState.Empty, _workspace.TextResult.State);
    }

    [Fact]
    public async Task FailedImportDuringOcr_LeavesTheRunAlone()
    {
        await _workspace.ImportFileAsync("first.png");
        var run = _workspace.TextResult.RunOcrCommand.ExecuteAsync(null);

        _import.Error = ImportErrors.Invalid("broken.png");
        await _workspace.ImportFileAsync("broken.png");

        Assert.True(_workspace.HasError);
        Assert.False(_engine.LastRun.CancellationToken.IsCancellationRequested);
        _engine.LastRun.Completion.SetResult(OcrSamples.TwoParagraphs());
        await run;
        Assert.Equal(TextResultState.Success, _workspace.TextResult.State);
    }
}
