using System.Diagnostics;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
using CoreOcrWord = SnapExtract.Core.Ocr.OcrWord;
using WinOcrEngine = Windows.Media.Ocr.OcrEngine;

namespace SnapExtract.OcrBenchmark.Engines;

// Reference baseline only: Windows OCR reports no confidence, which fails a hard SnapExtract requirement.
internal sealed class WindowsOcrBenchEngine : IBenchEngine
{
    private readonly WinOcrEngine _engine;

    private WindowsOcrBenchEngine(WinOcrEngine engine, string languageTag, double initMs)
    {
        _engine = engine;
        Languages = languageTag;
        InitMilliseconds = initMs;
        Id = $"winocr-{languageTag}";
        var neutral = languageTag.StartsWith("vi", StringComparison.OrdinalIgnoreCase) ? OcrLanguage.Vietnamese : OcrLanguage.English;
        Info = new OcrEngineInfo("Windows.Media.Ocr", Environment.OSVersion.Version.ToString(), providesWordConfidence: false, providesWordBounds: true, [neutral]);
    }

    public string Id { get; }
    public string Family => "Windows.Media.Ocr";
    public string ModelSet => "OS language pack";
    public string Languages { get; }
    public string Layout => "n/a";
    public double InitMilliseconds { get; }
    public OcrEngineInfo Info { get; }

    public static uint MaxImageDimension => WinOcrEngine.MaxImageDimension;

    public static IReadOnlyList<string> AvailableLanguageTags()
        => WinOcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToArray();

    public static bool IsSupported(string languageTag) => WinOcrEngine.IsLanguageSupported(new Language(languageTag));

    public static WindowsOcrBenchEngine? TryCreate(string languageTag)
    {
        var stopwatch = Stopwatch.StartNew();
        var engine = WinOcrEngine.TryCreateFromLanguage(new Language(languageTag));
        return engine is null ? null : new WindowsOcrBenchEngine(engine, languageTag, stopwatch.Elapsed.TotalMilliseconds);
    }

    public OcrPageResult Recognize(PageImage page)
    {
        if (page.Width > MaxImageDimension || page.Height > MaxImageDimension)
        {
            throw new BenchmarkException($"Page {page.Width}x{page.Height} exceeds Windows OCR max dimension {MaxImageDimension}.");
        }

        var gray = page.Pixels.Span;
        var bgra = new byte[page.Width * page.Height * 4];
        for (var y = 0; y < page.Height; y++)
        {
            for (var x = 0; x < page.Width; x++)
            {
                var v = gray[(y * page.Stride) + x];
                var o = ((y * page.Width) + x) * 4;
                bgra[o] = v;
                bgra[o + 1] = v;
                bgra[o + 2] = v;
                bgra[o + 3] = 255;
            }
        }

        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            CryptographicBuffer.CreateFromByteArray(bgra), BitmapPixelFormat.Bgra8, page.Width, page.Height, BitmapAlphaMode.Premultiplied);

        // WinRT async completes on the thread pool; never block the STA thread on it.
        var result = Task.Run(() => _engine.RecognizeAsync(bitmap).AsTask()).GetAwaiter().GetResult();

        var words = new List<CoreOcrWord>();
        var lineIndex = 0;
        foreach (var line in result.Lines)
        {
            var indexInLine = 0;
            foreach (var word in line.Words)
            {
                if (string.IsNullOrWhiteSpace(word.Text))
                {
                    continue;
                }

                var r = word.BoundingRect;
                var bounds = BoundingBox.FromEdges(
                    (int)Math.Max(0, Math.Floor(r.X)),
                    (int)Math.Max(0, Math.Floor(r.Y)),
                    (int)Math.Max(0, Math.Ceiling(r.X + r.Width)),
                    (int)Math.Max(0, Math.Ceiling(r.Y + r.Height)));
                words.Add(new CoreOcrWord(word.Text.Trim(), bounds, confidence: null, 0, lineIndex, indexInLine++));
            }

            lineIndex++;
        }

        return new OcrPageResult(page.PageNumber, page.Width, page.Height, words, Info, Info.AvailableLanguages);
    }

    public void Dispose()
    {
    }
}
