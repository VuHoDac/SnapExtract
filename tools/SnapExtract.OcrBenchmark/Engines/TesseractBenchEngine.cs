using System.Diagnostics;
using System.Text;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Tesseract;
using CoreOcrWord = SnapExtract.Core.Ocr.OcrWord;

namespace SnapExtract.OcrBenchmark.Engines;

internal sealed class TesseractBenchEngine : IBenchEngine
{
    private readonly TesseractEngine _engine;
    private readonly PageSegMode _segMode;

    public TesseractBenchEngine(string modelsRoot, string modelSet, string tessLanguages, PageSegMode segMode)
    {
        var stopwatch = Stopwatch.StartNew();
        _engine = new TesseractEngine(Path.Combine(modelsRoot, modelSet), tessLanguages, EngineMode.LstmOnly);
        InitMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

        _segMode = segMode;
        ModelSet = modelSet;
        Languages = tessLanguages;
        Layout = $"PSM {(int)segMode} ({segMode})";
        Id = $"tess-{modelSet}-{tessLanguages.Replace("script/", string.Empty).Replace('+', '_')}-psm{(int)segMode}";

        var neutral = tessLanguages.Split('+')
            .Select(l => l is "eng" ? OcrLanguage.English : OcrLanguage.Vietnamese)
            .Distinct();
        Info = new OcrEngineInfo("Tesseract", _engine.Version, providesWordConfidence: true, providesWordBounds: true, neutral);
    }

    public string Id { get; }
    public string Family => "Tesseract (NuGet Tesseract 5.2.0)";
    public string ModelSet { get; }
    public string Languages { get; }
    public string Layout { get; }
    public double InitMilliseconds { get; }
    public OcrEngineInfo Info { get; }
    public int WordsWithoutBox { get; private set; }

    public OcrPageResult Recognize(PageImage page)
    {
        using var pix = ToPix(page);
        using var result = _engine.Process(pix, _segMode);
        var words = ReadWords(result, out var withoutBox);
        WordsWithoutBox += withoutBox;
        return new OcrPageResult(page.PageNumber, page.Width, page.Height, words, Info, Info.AvailableLanguages);
    }

    // Shared with the mitigation engine so both read words identically.
    internal static List<CoreOcrWord> ReadWords(Page result, out int wordsWithoutBox)
    {
        using var iterator = result.GetIterator();

        var words = new List<CoreOcrWord>();
        wordsWithoutBox = 0;
        int block = -1, line = -1, indexInLine = 0;
        iterator.Begin();
        do
        {
            if (iterator.IsAtBeginningOf(PageIteratorLevel.Block))
            {
                block++;
            }

            if (iterator.IsAtBeginningOf(PageIteratorLevel.TextLine))
            {
                line++;
                indexInLine = 0;
            }

            var text = iterator.GetText(PageIteratorLevel.Word);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            BoundingBox bounds;
            if (iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var rect))
            {
                bounds = BoundingBox.FromEdges(Math.Max(0, rect.X1), Math.Max(0, rect.Y1), Math.Max(0, rect.X2), Math.Max(0, rect.Y2));
            }
            else
            {
                wordsWithoutBox++;
                bounds = new BoundingBox(0, 0, 0, 0);
            }

            var confidence = Confidence.FromPercentage(iterator.GetConfidence(PageIteratorLevel.Word));
            words.Add(new CoreOcrWord(
                text.Trim().Normalize(NormalizationForm.FormC),
                bounds,
                confidence,
                Math.Max(0, block),
                Math.Max(0, line),
                indexInLine++));
        }
        while (iterator.Next(PageIteratorLevel.Word));

        return words;
    }

    // Raw Gray8 copy via Leptonica's own byte accessor: no encoded image ever reaches the native decoders.
    internal static unsafe Pix ToPix(PageImage page)
    {
        if (page.Format != PagePixelFormat.Gray8)
        {
            throw new BenchmarkException("Benchmark pages must be Gray8.");
        }

        var pix = Pix.Create(page.Width, page.Height, 8);
        pix.XRes = page.Dpi;
        pix.YRes = page.Dpi;
        var data = pix.GetData();
        var source = page.Pixels.Span;
        var basePointer = (uint*)data.Data;
        for (var y = 0; y < page.Height; y++)
        {
            var line = basePointer + (y * data.WordsPerLine);
            var row = source.Slice(y * page.Stride, page.Width);
            for (var x = 0; x < page.Width; x++)
            {
                PixData.SetDataByte(line, x, row[x]);
            }
        }

        return pix;
    }

    public void Dispose() => _engine.Dispose();
}
