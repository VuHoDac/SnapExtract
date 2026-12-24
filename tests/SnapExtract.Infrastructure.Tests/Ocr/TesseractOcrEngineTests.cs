using System.IO;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using SnapExtract.Infrastructure.Ocr;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

// Every path here fails before the native engine starts, so these run without Tesseract binaries or real models.
public sealed class TesseractOcrEngineTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "SnapExtract.Tests", Guid.NewGuid().ToString("N"));

    public TesseractOcrEngineTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Info_BeforeFirstUse_DescribesEngineWithoutStartingIt()
    {
        using var engine = CreateEngine();

        Assert.Equal("Tesseract", engine.Info.Name);
        Assert.Equal("not started", engine.Info.Version);
        Assert.True(engine.Info.ProvidesWordConfidence);
        Assert.True(engine.Info.ProvidesWordBounds);
        Assert.Empty(engine.Info.AvailableLanguages);
    }

    [Fact]
    public void Info_ListsOnlyLanguagesWhoseModelFileIsPresent()
    {
        // Placeholder bytes: only file presence is checked here, the native engine never reads it.
        File.WriteAllBytes(Path.Combine(_directory, "vie.traineddata"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(_directory, "fra.traineddata"), [1, 2, 3]);
        using var engine = CreateEngine();

        Assert.Equal(new[] { OcrLanguage.Vietnamese }, engine.Info.AvailableLanguages.ToArray());
        Assert.True(engine.Info.SupportsAll([OcrLanguage.Vietnamese]));
        Assert.False(engine.Info.SupportsAll([OcrLanguage.English]));
    }

    [Fact]
    public void Info_MissingModelDirectory_ReportsNoLanguages()
    {
        using var engine = new TesseractOcrEngine(new TesseractOcrOptions { ModelDirectory = Path.Combine(_directory, "absent") });

        Assert.Empty(engine.Info.AvailableLanguages);
    }

    [Fact]
    public void Options_RejectBlankModelDirectory()
        => Assert.Throws<ArgumentException>(() => new TesseractOcrOptions { ModelDirectory = " " });

    [Fact]
    public async Task Recognize_UnsupportedLanguage_ThrowsOcrEngineException()
    {
        using var engine = CreateEngine();

        var ex = await Assert.ThrowsAsync<OcrEngineException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.FromCode("fr")]), null, TestContext.Current.CancellationToken));

        Assert.Contains("'fr'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Recognize_MissingModel_ThrowsOcrEngineExceptionWithoutPath()
    {
        using var engine = CreateEngine();

        var ex = await Assert.ThrowsAsync<OcrEngineException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.Vietnamese]), null, TestContext.Current.CancellationToken));

        Assert.Contains("'vi'", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_directory, ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("traineddata", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Recognize_AfterFailure_ReleasesTheEngineForTheNextCall()
    {
        using var engine = CreateEngine();
        var request = new OcrRequest([OcrLanguage.English]);
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<OcrEngineException>(() => engine.RecognizeAsync(BlankPage(), request, null, ct));

        // A leaked gate would make this wait forever instead of failing the same way.
        var second = engine.RecognizeAsync(BlankPage(), request, null, ct);
        await Assert.ThrowsAsync<OcrEngineException>(() => second.WaitAsync(TimeSpan.FromSeconds(10), ct));
    }

    [Fact]
    public async Task Recognize_CancelledToken_ThrowsOperationCanceled()
    {
        using var engine = CreateEngine();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), null, cts.Token));
    }

    [Fact]
    public async Task Recognize_AfterDispose_ThrowsObjectDisposed()
    {
        var engine = CreateEngine();
        engine.Dispose();
        engine.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Recognize_NullArguments_Throw()
    {
        using var engine = CreateEngine();
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentNullException>(() => engine.RecognizeAsync(null!, new OcrRequest([OcrLanguage.English]), null, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => engine.RecognizeAsync(BlankPage(), null!, null, ct));
    }

    private TesseractOcrEngine CreateEngine() => new(new TesseractOcrOptions { ModelDirectory = _directory });

    private static PageImage BlankPage()
    {
        var pixels = new byte[16 * 16];
        Array.Fill(pixels, (byte)255);
        return new PageImage(1, 16, 16, 16, PagePixelFormat.Gray8, 300, pixels);
    }
}
