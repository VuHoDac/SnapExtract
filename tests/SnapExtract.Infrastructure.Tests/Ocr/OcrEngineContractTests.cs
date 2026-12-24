using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

// Shared IOcrEngine contract: every adapter derives from this, so a replacement engine is held to the same behaviour.
public abstract class OcrEngineContractTests
{
    protected const int Dpi = 300;

    // Returns an engine with English and Vietnamese available.
    protected abstract IOcrEngine CreateEngine();

    [Fact]
    public async Task Vietnamese_ReturnsNfcWordsWithBoxesConfidenceAndPageInfo()
    {
        using var engine = CreateEngine();
        var page = RenderText("Xin chào Việt Nam 2026", transparent: false);

        var result = await engine.RecognizeAsync(page, new OcrRequest([OcrLanguage.Vietnamese]), null, TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.Words);
        Assert.All(result.Words, w => Assert.True(w.Text.IsNormalized(NormalizationForm.FormC)));
        Assert.All(result.Words, w => Assert.Equal(result.Engine.ProvidesWordConfidence, w.Confidence.HasValue));
        if (result.Engine.ProvidesWordBounds)
        {
            Assert.All(result.Words, w =>
            {
                Assert.True(w.Bounds.Width > 0 && w.Bounds.Height > 0);
                Assert.True(w.Bounds.Right <= page.Width && w.Bounds.Bottom <= page.Height);
            });
        }

        var text = result.ToPlainText();
        Assert.Contains("Vi\u1EC7t", text, StringComparison.Ordinal);
        Assert.Contains("Nam", text, StringComparison.Ordinal);
        Assert.Contains("2026", text, StringComparison.Ordinal);
        Assert.Equal(page.PageNumber, result.PageNumber);
        Assert.Equal(page.Width, result.ImageWidth);
        Assert.Equal(page.Height, result.ImageHeight);
        Assert.Equal(new[] { OcrLanguage.Vietnamese }, result.Languages.ToArray());
        Assert.Equal(engine.Info.Name, result.Engine.Name);
        Assert.Equal(engine.Info.Version, result.Engine.Version);
        Assert.True(result.Engine.SupportsAll([OcrLanguage.English, OcrLanguage.Vietnamese]));
    }

    [Fact]
    public async Task Bgra32_TransparentBackground_IsCompositedOntoWhite()
    {
        using var engine = CreateEngine();
        var page = RenderText("Invoice 48213 total", transparent: true);
        Assert.Equal(PagePixelFormat.Bgra32, page.Format);

        var result = await engine.RecognizeAsync(page, new OcrRequest([OcrLanguage.English]), null, TestContext.Current.CancellationToken);

        Assert.Contains("48213", result.ToPlainText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlankPage_ReturnsEmptyResultAndProgressInRange()
    {
        using var engine = CreateEngine();
        var progress = new RecordingProgress();

        var result = await engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), progress, TestContext.Current.CancellationToken);

        Assert.Empty(result.Words);
        Assert.Equal(string.Empty, result.ToPlainText());
        var values = progress.Values;
        Assert.NotEmpty(values);
        Assert.All(values, v => Assert.InRange(v, 0d, 1d));
    }

    [Fact]
    public async Task UnsupportedLanguage_ThrowsOcrEngineException()
    {
        using var engine = CreateEngine();

        // "zz" is well-formed but unassigned in ISO 639-1, so no engine can support it.
        await Assert.ThrowsAsync<OcrEngineException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.FromCode("zz")]), null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CancelledToken_ThrowsOperationCanceled()
    {
        using var engine = CreateEngine();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.RecognizeAsync(BlankPage(), new OcrRequest([OcrLanguage.English]), null, cts.Token));
    }

    [Fact]
    public async Task LanguageChange_ChangesWhatIsRecognized()
    {
        using var engine = CreateEngine();
        var page = RenderText("Xin chào Việt Nam 2026", transparent: false);
        var ct = TestContext.Current.CancellationToken;

        var english = await engine.RecognizeAsync(page, new OcrRequest([OcrLanguage.English]), null, ct);
        var vietnamese = await engine.RecognizeAsync(page, new OcrRequest([OcrLanguage.Vietnamese]), null, ct);
        var mixed = await engine.RecognizeAsync(page, new OcrRequest([OcrLanguage.Vietnamese, OcrLanguage.English]), null, ct);

        // Same pixels each time: English has no "ệ", so only a real switch can make the word appear.
        Assert.Contains("2026", english.ToPlainText(), StringComparison.Ordinal);
        Assert.DoesNotContain("Vi\u1EC7t", english.ToPlainText(), StringComparison.Ordinal);
        Assert.Contains("Vi\u1EC7t", vietnamese.ToPlainText(), StringComparison.Ordinal);
        Assert.Contains("2026", mixed.ToPlainText(), StringComparison.Ordinal);
        Assert.Equal(new[] { OcrLanguage.Vietnamese, OcrLanguage.English }, mixed.Languages.ToArray());
    }

    [Fact]
    public async Task CancelFromProgress_ThrowsAndEngineStaysUsable()
    {
        using var engine = CreateEngine();
        var page = RenderText("Cancellation check 12345", transparent: false);
        var request = new OcrRequest([OcrLanguage.English]);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var progress = new CancellingProgress(cts);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.RecognizeAsync(page, request, progress, cts.Token));

        // Proves the call had started and was cancelled from inside, not rejected up front.
        Assert.True(progress.CancelRequested);

        var second = await engine.RecognizeAsync(page, request, null, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        Assert.Contains("12345", second.ToPlainText(), StringComparison.Ordinal);
    }

    protected static PageImage BlankPage()
    {
        var pixels = new byte[400 * 300];
        Array.Fill(pixels, (byte)255);
        return new PageImage(1, 400, 300, 400, PagePixelFormat.Gray8, Dpi, pixels);
    }

    // WPF rendering needs an STA thread; Gray8 on white, or Bgra32 with a transparent background.
    protected static PageImage RenderText(string text, bool transparent) => RunOnSta(() =>
    {
        const double widthDip = 820, heightDip = 110;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (!transparent)
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, widthDip, heightDip));
            }

            var formatted = new FormattedText(
                text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Arial"), 20, Brushes.Black, Dpi / 96d);
            dc.DrawText(formatted, new Point(24, 30));
        }

        var width = (int)(widthDip * Dpi / 96);
        var height = (int)(heightDip * Dpi / 96);
        var target = new RenderTargetBitmap(width, height, Dpi, Dpi, PixelFormats.Pbgra32);
        target.Render(visual);

        var format = transparent ? PixelFormats.Bgra32 : PixelFormats.Gray8;
        var converted = new FormatConvertedBitmap(target, format, null, 0);
        var stride = width * (format.BitsPerPixel / 8);
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);
        return new PageImage(1, width, height, stride, transparent ? PagePixelFormat.Bgra32 : PagePixelFormat.Gray8, Dpi, pixels);
    });

    private static T RunOnSta<T>(Func<T> func)
    {
        T? result = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = func();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
        {
            ExceptionDispatchInfo.Throw(error);
        }

        return result!;
    }

    // Cancels synchronously on the first report, so the engine always sees the cancellation at its next check.
    private sealed class CancellingProgress(CancellationTokenSource cts) : IProgress<double>
    {
        private volatile bool _cancelRequested;

        public bool CancelRequested => _cancelRequested;

        public void Report(double value)
        {
            _cancelRequested = true;
            cts.Cancel();
        }
    }

    // Synchronous recorder: Progress<T> would post to a context and make the assertions racy.
    private sealed class RecordingProgress : IProgress<double>
    {
        private readonly Lock _lock = new();
        private readonly List<double> _values = [];

        public double[] Values
        {
            get
            {
                lock (_lock)
                {
                    return _values.ToArray();
                }
            }
        }

        public void Report(double value)
        {
            lock (_lock)
            {
                _values.Add(value);
            }
        }
    }
}
