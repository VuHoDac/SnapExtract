using System.IO;
using SnapExtract.App.ViewModels;
using SnapExtract.Application.Export;
using SnapExtract.Core.Ocr;
using SnapExtract.Core.Settings;
using Xunit;

namespace SnapExtract.App.Tests.ViewModels;

public sealed class TextResultViewModelTests
{
    private const string SampleText = "Hello world\nTotal 42\n\nBye";

    private readonly FakeOcrEngine _engine = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeConfirmation _confirmation = new();
    private readonly FakeFilePicker _filePicker = new();
    private readonly TextResultViewModel _viewModel;

    public TextResultViewModelTests() => _viewModel = CreateViewModel(_engine);

    [Fact]
    public void WithoutImage_IsEmptyAndNothingCanRun()
    {
        Assert.Equal(TextResultState.Empty, _viewModel.State);
        Assert.True(_viewModel.ShowPlaceholder);
        Assert.False(_viewModel.RunOcrCommand.CanExecute(null));
        Assert.False(_viewModel.CancelOcrCommand.CanExecute(null));
        Assert.False(_viewModel.CopyTextCommand.CanExecute(null));
    }

    [Fact]
    public async Task Run_UsesDefaultLanguageAndShowsTextWithLineBreaks()
    {
        var page = OcrSamples.Page();
        _viewModel.SetPage(page, "scan.png");

        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);

        Assert.Equal(TextResultState.Running, _viewModel.State);
        Assert.False(_viewModel.RunOcrCommand.CanExecute(null));
        Assert.True(_viewModel.CancelOcrCommand.CanExecute(null));
        Assert.Same(page, _engine.LastRun.Page);
        Assert.Equal(new[] { OcrLanguage.English }, _engine.LastRun.Request.Languages.ToArray());

        var result = OcrSamples.TwoParagraphs();
        _engine.LastRun.Completion.SetResult(result);
        await run;

        Assert.Equal(TextResultState.Success, _viewModel.State);
        Assert.Equal(SampleText, _viewModel.EditedText);
        Assert.Same(result, _viewModel.Result);
        Assert.False(_viewModel.IsEdited);
        Assert.True(_viewModel.RunOcrCommand.CanExecute(null));
        Assert.False(_viewModel.CancelOcrCommand.CanExecute(null));
    }

    [Fact]
    public async Task LowConfidenceWords_AreHighlightedButNotChanged()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());

        // 0.60 equals the threshold and a missing confidence is unknown, so neither is highlighted.
        var word = Assert.Single(_viewModel.LowConfidenceWords);
        Assert.Equal("42", word.Text);
        Assert.Contains("42", _viewModel.EditedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editing_ChangesOnlyTheEditedText()
    {
        var result = OcrSamples.TwoParagraphs();
        await RecognizeAsync("scan.png", result);

        _viewModel.EditedText = "completely different";

        Assert.True(_viewModel.IsEdited);
        Assert.Same(result, _viewModel.Result);
        Assert.Equal(SampleText, _viewModel.Result!.ToPlainText());
        Assert.Equal("42", Assert.Single(_viewModel.LowConfidenceWords).Text);
    }

    [Fact]
    public async Task ClearingTheText_KeepsTheEditorOpenAndDisablesCopy()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());

        _viewModel.EditedText = string.Empty;

        Assert.True(_viewModel.HasText);
        Assert.False(_viewModel.CopyTextCommand.CanExecute(null));
        Assert.False(_viewModel.SaveTextCommand.CanExecute(null));
    }

    [Fact]
    public async Task NoWords_IsReportedAsNoText()
    {
        await RecognizeAsync("blank.png", OcrSamples.Result());

        Assert.Equal(TextResultState.NoText, _viewModel.State);
        Assert.True(_viewModel.ShowPlaceholder);
        Assert.Equal("No text was recognized in this image.", _viewModel.PlaceholderText);
        Assert.False(_viewModel.CopyTextCommand.CanExecute(null));
    }

    [Fact]
    public async Task EngineFailure_KeepsPreviousResultAndEdits()
    {
        var result = OcrSamples.TwoParagraphs();
        await RecognizeAsync("scan.png", result);
        _viewModel.EditedText = "my edits";

        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);
        _engine.LastRun.Completion.SetException(new OcrEngineException("Language data is missing."));
        await run;

        Assert.Equal(TextResultState.Failed, _viewModel.State);
        Assert.True(_viewModel.IsFailed);
        Assert.StartsWith("Language data is missing.", _viewModel.Message, StringComparison.Ordinal);
        Assert.Equal("my edits", _viewModel.EditedText);
        Assert.Same(result, _viewModel.Result);
        Assert.Single(_viewModel.LowConfidenceWords);
        Assert.True(_viewModel.RunOcrCommand.CanExecute(null));
    }

    [Fact]
    public async Task UnexpectedFailure_DoesNotShowInternalDetails()
    {
        _viewModel.SetPage(OcrSamples.Page(), "scan.png");
        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);
        _engine.LastRun.Completion.SetException(new InvalidOperationException("internal detail"));
        await run;

        Assert.Equal(TextResultState.Failed, _viewModel.State);
        Assert.DoesNotContain("internal detail", _viewModel.Message, StringComparison.Ordinal);
        Assert.True(_viewModel.ShowPlaceholder);
    }

    [Fact]
    public async Task Cancel_KeepsPreviousResultAndAllowsAnotherRun()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());

        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);
        _viewModel.CancelOcrCommand.Execute(null);
        await run;

        Assert.True(_engine.LastRun.CancellationToken.IsCancellationRequested);
        Assert.Equal(TextResultState.Cancelled, _viewModel.State);
        Assert.Equal(SampleText, _viewModel.EditedText);
        Assert.True(_viewModel.RunOcrCommand.CanExecute(null));
    }

    [Fact]
    public async Task RunWhileRunning_IsIgnored()
    {
        _viewModel.SetPage(OcrSamples.Page(), "scan.png");
        var first = _viewModel.RunOcrCommand.ExecuteAsync(null);

        await _viewModel.RunOcrCommand.ExecuteAsync(null);

        Assert.Single(_engine.Runs);
        _engine.LastRun.Completion.SetResult(OcrSamples.TwoParagraphs());
        await first;
        Assert.Equal(TextResultState.Success, _viewModel.State);
    }

    [Fact]
    public async Task RunAgain_AfterEditing_AsksAndKeepsTextWhenDeclined()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        _viewModel.EditedText = "my edits";
        _confirmation.Answer = false;

        await _viewModel.RunOcrCommand.ExecuteAsync(null);

        Assert.Equal(1, _confirmation.Asked);
        Assert.Single(_engine.Runs);
        Assert.Equal("my edits", _viewModel.EditedText);
        Assert.Equal(TextResultState.Success, _viewModel.State);
    }

    [Fact]
    public async Task RunAgain_WithoutEdits_DoesNotAsk()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        await RecognizeAsync("scan.png", OcrSamples.Result(OcrSamples.Word("Second", 0.9f, 0, 0, 0)));

        Assert.Equal(0, _confirmation.Asked);
        Assert.Equal("Second", _viewModel.EditedText);
        Assert.Empty(_viewModel.LowConfidenceWords);
    }

    [Fact]
    public async Task NewImageDuringRun_CancelsItAndIgnoresItsOutcome()
    {
        _viewModel.SetPage(OcrSamples.Page(), "first.png");
        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);
        var firstRun = _engine.LastRun;

        _viewModel.SetPage(OcrSamples.Page(), "second.png");
        await run;

        Assert.True(firstRun.CancellationToken.IsCancellationRequested);
        Assert.Equal(TextResultState.Empty, _viewModel.State);
        Assert.Equal(string.Empty, _viewModel.Message);
        Assert.Null(_viewModel.Result);
        Assert.True(_viewModel.RunOcrCommand.CanExecute(null));
    }

    [Fact]
    public async Task NewImage_KeepsExistingTextButRemovesHighlights()
    {
        await RecognizeAsync("first.png", OcrSamples.TwoParagraphs());
        _viewModel.EditedText = "my edits";

        _viewModel.SetPage(OcrSamples.Page(), "second.png");

        Assert.Equal("my edits", _viewModel.EditedText);
        Assert.Contains("first.png", _viewModel.Message, StringComparison.Ordinal);
        Assert.Empty(_viewModel.LowConfidenceWords);
    }

    [Fact]
    public async Task Copy_UsesEditedTextWithWindowsLineBreaks()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        _viewModel.EditedText = "Line 1\nLine 2\r\n\r\nLine 3";

        _viewModel.CopyTextCommand.Execute(null);

        Assert.Equal("Line 1\r\nLine 2\r\n\r\nLine 3", _clipboard.Text);
        Assert.Equal("Copied to clipboard.", _viewModel.ActionFeedback);

        _viewModel.EditedText += "!";
        Assert.Equal(string.Empty, _viewModel.ActionFeedback);
    }

    [Fact]
    public async Task Copy_BlockedClipboard_IsReported()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        _clipboard.Blocked = true;

        _viewModel.CopyTextCommand.Execute(null);

        Assert.Contains("in use", _viewModel.ActionFeedback, StringComparison.Ordinal);
    }

    [Fact]
    public void Languages_OfferEnglishFirstAndVietnameseSecond()
    {
        Assert.Equal(new[] { "English", "Vietnamese" }, _viewModel.Languages.Select(l => l.DisplayName).ToArray());
        Assert.Equal(OcrLanguage.English, _viewModel.SelectedLanguage.Language);
    }

    [Fact]
    public void Languages_WithoutInstalledModels_StillOfferTheDefault()
    {
        var engine = new FakeOcrEngine { Info = new OcrEngineInfo("Fake", "1", true, true, []) };

        var viewModel = CreateViewModel(engine);

        Assert.Equal(OcrLanguage.English, Assert.Single(viewModel.Languages).Language);
    }

    [Fact]
    public async Task SelectedLanguage_IsRequestedAloneAndLockedWhileRunning()
    {
        _viewModel.SetPage(OcrSamples.Page(), "scan.png");
        _viewModel.SelectedLanguage = _viewModel.Languages.Single(l => l.Language == OcrLanguage.Vietnamese);

        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);

        Assert.Equal(new[] { OcrLanguage.Vietnamese }, _engine.LastRun.Request.Languages.ToArray());
        Assert.False(_viewModel.CanChangeLanguage);

        _engine.LastRun.Completion.SetResult(OcrSamples.TwoParagraphs());
        await run;
        Assert.True(_viewModel.CanChangeLanguage);
    }

    [Fact]
    public async Task Save_WritesTheEditedTextAndSuggestsTheImageName()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        _viewModel.EditedText = "my edits\nline 2";
        var directory = Directory.CreateTempSubdirectory("SnapExtract.Tests.");
        try
        {
            _filePicker.SavePath = Path.Combine(directory.FullName, "result.txt");

            await _viewModel.SaveTextCommand.ExecuteAsync(null);

            Assert.Equal("scan.txt", _filePicker.SuggestedFileName);
            Assert.Equal("my edits\r\nline 2", await File.ReadAllTextAsync(_filePicker.SavePath, TestContext.Current.CancellationToken));
            Assert.Equal("Saved to result.txt.", _viewModel.ActionFeedback);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Save_CancelledDialog_DoesNothing()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());

        await _viewModel.SaveTextCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, _viewModel.ActionFeedback);
    }

    [Fact]
    public async Task Save_Failure_IsReportedWithoutThePath()
    {
        await RecognizeAsync("scan.png", OcrSamples.TwoParagraphs());
        var missingDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        _filePicker.SavePath = Path.Combine(missingDirectory, "result.txt");

        await _viewModel.SaveTextCommand.ExecuteAsync(null);

        Assert.StartsWith("result.txt could not be saved.", _viewModel.ActionFeedback, StringComparison.Ordinal);
        Assert.DoesNotContain(missingDirectory, _viewModel.ActionFeedback, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(SampleText, _viewModel.EditedText);
    }

    private TextResultViewModel CreateViewModel(FakeOcrEngine engine)
        => new(engine, new AppSettings(), _clipboard, _confirmation, _filePicker, new TextFileExporter());

    private async Task RecognizeAsync(string name, OcrPageResult result)
    {
        _viewModel.SetPage(OcrSamples.Page(), name);
        var run = _viewModel.RunOcrCommand.ExecuteAsync(null);
        _engine.LastRun.Completion.SetResult(result);
        await run;
    }
}
